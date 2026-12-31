using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Services;
using VinaFlash.Application.Speaking;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Speaking;

namespace VinaFlash.Mobile.ViewModels;

/// <summary>Vì sao chưa nói chuyện được. Mỗi trường hợp một màn riêng, luôn có lối đi tiếp.</summary>
public enum BongDoor { None, SignIn, BirthYear, TooYoung, Consent, MyTurns, MyWeek, AppTurns, Offline, Paused, Broken }

/// <summary>Một lời trong cuộc trò chuyện. Lời của Bông dài dần theo từng câu máy chủ gửi về.</summary>
public sealed partial class BongLine : ObservableObject
{
    public required bool IsMine { get; init; }
    public bool Spoken { get; init; }
    public List<string> Sentences { get; } = [];

    /// <summary>Mã trên máy chủ, có từ lúc nhận đủ lời.</summary>
    public Guid? Id { get; set; }

    [ObservableProperty] private string _text = string.Empty;

    /// <summary>Đã báo là không ổn: chữ được thay đi, không nghe lại hay chép được nữa.</summary>
    [ObservableProperty] private bool _isHidden;
    [ObservableProperty] private string? _meaning;
    [ObservableProperty] private bool _showsMeaning;
    [ObservableProperty] private AiTutorCorrectionDto? _fix;
    [ObservableProperty] private IReadOnlyList<AiTutorWordDto> _words = [];

    /// <summary>Chưa gửi được, hoặc Bông đang nói thì đứt.</summary>
    [ObservableProperty] private bool _isBroken;

    /// <summary>Đang đọc thành tiếng lời này.</summary>
    [ObservableProperty] private bool _isPlaying;

    /// <summary>Đã nhận đủ. Lời đang tới dở thì chưa bày nút nghe lại, xem nghĩa, để chữ hiện ra nhanh nhất.</summary>
    [ObservableProperty] private bool _isDone = true;

    public void Add(string sentence)
    {
        Sentences.Add(sentence);
        Text = Text.Length == 0 ? sentence : $"{Text} {sentence}";
    }

    public void Hide()
    {
        Sentences.Clear();
        (Meaning, Fix, Words, ShowsMeaning) = (null, null, [], false);
        IsHidden = true;
        Text = AppStrings.BaoAiDaAn;
    }
}

/// <summary>
/// Cuộc trò chuyện với Bông: nghe, gửi, nhận từng câu, đọc ngay câu đầu tiên. Trang chỉ vẽ lại những gì có ở đây.
/// Mọi thuộc tính đổi trên luồng giao diện.
/// </summary>
public sealed partial class BongViewModel(
    IApiClient api, ITextToSpeechService voice, ISpeechRecognizer ears, IHapticFeedbackService haptic,
    ILocalLearningRepository learning, ILearnerStore learner, Application.Effects.SoundGate gate) : ObservableObject
{
    private const string MutedKey = "bong.muted", VietnameseKey = "bong.vietnamese";

    /// <summary>Cao và tươi hơn giọng thường nhưng vẫn rõ, vì đây là app dạy nghe.</summary>
    private static readonly SpeechTurnOptions Voice = new(Rate: 0.95, Pitch: 1.22);

    private static readonly TimeSpan LongestTalk = TimeSpan.FromSeconds(60), WakesUp = TimeSpan.FromSeconds(2.5);

    private AiTutorSessionDto? _session;
    private Task<bool>? _opening;
    private CancellationTokenSource _here = new();
    private CancellationTokenSource? _saying;
    private (string Text, string Key) _pending = (string.Empty, string.Empty);
    private int _freeSilences;

    /// <summary>Lượt nghe hay gửi mới nhất. Bông đang nói mà người học nói tiếp thì lượt cũ phải biết mình đã bị cắt lời.</summary>
    private int _turn;
    private bool _warnedVoice, _sendWhenHeard;

    /// <summary>
    /// Một cuộc trò chuyện có thể dài hàng trăm lời, mà dựng một bong bóng trên máy yếu mất cả trăm mili giây: dựng hết một lúc là đứng máy.
    /// Mở màn thì hiện ngay <see cref="AtOnce"/> lời cuối, thêm dần cho đủ <see cref="AtOpen"/>; đang nói mà vượt <see cref="AtMost"/> thì cất bớt lời cũ.
    /// </summary>
    private const int AtOnce = 2, AtOpen = 10, AtMost = 24;

    private readonly List<BongLine> _older = [];

    /// <summary>Còn lời cũ chưa bày ra.</summary>
    [ObservableProperty] private bool _hasOlder;

    public ObservableCollection<BongLine> Lines { get; } = [];
    public ObservableCollection<string> Hints { get; } = [];

    [ObservableProperty] private BongDoing _doing = BongDoing.Idle;
    [ObservableProperty] private string _stateText = AppStrings.BongDangCho;
    [ObservableProperty] private BongDoor _door;
    [ObservableProperty] private string _doorText = string.Empty;
    [ObservableProperty] private string _draft = string.Empty;
    [ObservableProperty] private bool _isHearing;

    /// <summary>Micro đã mở thật, không chỉ vừa bấm.</summary>
    [ObservableProperty] private bool _isMicOpen;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isHandsFree;
    [ObservableProperty] private bool _isMuted = Preferences.Default.Get(MutedKey, false);
    [ObservableProperty] private bool _hearsVietnamese = Preferences.Default.Get(VietnameseKey, false);
    [ObservableProperty] private string? _notice;

    /// <summary>Micro bị tắt vĩnh viễn: hiện nút mở cài đặt.</summary>
    [ObservableProperty] private bool _micBlocked;
    [ObservableProperty] private string? _turnsLeft;
    [ObservableProperty] private bool _hasMemory;

    public int MinimumAge { get; private set; } = 18;
    public bool CanSpeak => ears.IsNativeSpeechSupported;
    public bool CanHearVietnamese => ears.HearsVietnamese;

    /// <summary>Mặt mới cho Bông.</summary>
    public event Action<BongFace>? Felt;

    /// <summary>Độ to của giọng đang nghe.</summary>
    public event Action<double>? Level;

    /// <summary>Có lời mới ở cuối.</summary>
    public event Action? Grew;

    /// <summary>Vừa bày thêm lời cũ ở trên cùng; true là phải giữ nguyên chỗ đang đọc, false là vẫn nằm ở cuối.</summary>
    public event Action<bool>? GrewAbove;

    partial void OnIsMutedChanged(bool value)
    {
        Preferences.Default.Set(MutedKey, value);
        if (value) Hush();
    }

    partial void OnHearsVietnameseChanged(bool value) => Preferences.Default.Set(VietnameseKey, value);

    // ---------------------------------------------------------------- Mở màn

    /// <summary>Vào màn: làm sẵn mọi thứ để câu đầu tiên không phải chờ.</summary>
    public async Task OpenAsync()
    {
        if (_here.IsCancellationRequested) _here = new CancellationTokenSource();
        voice.Prepare(Voice);
        // Windows: mô hình nghe tốn chừng 300 MB, nên chỉ nạp khi đã chắc vào được, không nạp cho người còn ở cửa
        if (!OperatingSystem.IsWindows()) ears.Prepare();
        if (_session is not null && Door == BongDoor.None)
        {
            if (OperatingSystem.IsWindows()) ears.Prepare();
            Rest();
            return;
        }

        await (_opening is { IsCompleted: false } ? _opening : _opening = EnterAsync(_here.Token));
    }

    /// <summary>Rời màn hay thu nhỏ app: ngừng đọc, đóng micro, ngắt lượt đang chạy.</summary>
    public void Leave()
    {
        IsHandsFree = false;
        _here.Cancel();
        Hush();
        if (IsHearing) _ = ears.CancelAsync();
        Rest();
    }

    private async Task<bool> EnterAsync(CancellationToken ct)
    {
        Notice = null;
        using var asleep = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var waking = SayWakingAsync(asleep.Token);
        try
        {
            Result<AiTutorQuotaDto> status;
            for (int tries = 0; ; tries++)
            {
                status = await api.GetAiTutorStatusAsync(ct);
                // Máy chủ vừa bị đánh thức hay trả lỗi vài lượt đầu; mất mạng thật thì nói ngay
                bool starting = status.ErrorCode is "HTTP_502" or "HTTP_503" or "HTTP_504" || (status.ErrorCode == "NETWORK_ERROR" && Connected);
                if (!starting || tries >= 5) break;
                await Task.Delay(TimeSpan.FromSeconds(4), ct);
            }

            ct.ThrowIfCancellationRequested();
            if (status.Value is not { } quota)
            {
                Close(status.ErrorCode switch
                {
                    "NOT_AUTHENTICATED" or "SESSION_EXPIRED" => BongDoor.SignIn,
                    "NETWORK_ERROR" when !Connected => BongDoor.Offline,
                    _ => BongDoor.Broken
                });
                return false;
            }

            Hear(quota);
            // Hết cuộc thử của tuần vẫn được nói nốt cuộc đang dở trong ngày: cứ hỏi máy chủ, máy chủ từ chối thì mới đóng cửa
            if (DoorOf(quota) is var door and not BongDoor.None && !(door == BongDoor.MyWeek && quota.HasBong))
            {
                Close(door, quota);
                return false;
            }

            if (OperatingSystem.IsWindows()) ears.Prepare();
            return await StartAsync(fresh: false, quota.HasBong, ct);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        finally
        {
            asleep.Cancel();
            await waking;
        }
    }

    private async Task SayWakingAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(WakesUp, ct);
            // Hết giờ đúng lúc giao diện đang bận bày trò chuyện: máy chủ đã dậy rồi, đừng nói là đang dậy
            if (ct.IsCancellationRequested) return;
            Set(BongDoing.Asleep, AppStrings.BongDangThucDay);
        }
        catch (OperationCanceledException)
        {
            // Dậy rồi
        }
    }

    private async Task<bool> StartAsync(bool fresh, bool hasBong, CancellationToken ct)
    {
        // Máy chủ cũ chưa biết Bông: trò chuyện tự do theo cách cũ
        var request = new StartAiTutorSessionRequest(hasBong ? BongPersona.Code : AiTutorPolicyAndGuardEngine.FreeTalkCode, Fresh: fresh);
        var started = await AiConsent.WithAsync(() => api.StartAiTutorSessionAsync(request, ct));
        ct.ThrowIfCancellationRequested();
        if (started.Value is not { } session)
        {
            Refuse(started.ErrorCode, started.ErrorMessage, null);
            return false;
        }

        Door = BongDoor.None;
        bool resumed = session.Messages.Any(m => m.Role == AiTutorRole.User);
        Take(session);
        Rest();
        if (!resumed && Lines.LastOrDefault() is { IsMine: false } hello)
        {
            Felt?.Invoke(BongFace.Happy);
            Safely.Run(() => PlayAsync(hello, ct));
        }

        return true;
    }

    private void Take(AiTutorSessionDto session)
    {
        _session = session;
        Lines.Clear();
        _older.Clear();
        _older.AddRange(session.Messages.DistinctBy(m => m.Id).Select(LineOf));
        foreach (var line in _older.TakeLast(AtOnce)) Lines.Add(line);
        _older.RemoveRange(_older.Count - Lines.Count, Lines.Count);
        Safely.Run(() => UnfoldAsync(AtOpen - AtOnce, reading: false));
        ShowHints(session.Messages.LastOrDefault(m => m.Role == AiTutorRole.Assistant)?.Hints);
        Grew?.Invoke();
    }

    [RelayCommand]
    private Task ShowOlderAsync() => UnfoldAsync(AtOpen, reading: true);

    /// <summary>Bày thêm lời cũ, từng lời một để giao diện không khựng.</summary>
    private async Task UnfoldAsync(int count, bool reading)
    {
        var session = _session;
        for (int i = 0; i < count && _older.Count > 0; i++)
        {
            await Task.Delay(30);
            if (_session?.Id != session?.Id || _older.Count == 0) return;
            var line = _older[^1];
            _older.RemoveAt(_older.Count - 1);
            Lines.Insert(0, line);
            GrewAbove?.Invoke(reading);
        }

        HasOlder = _older.Count > 0;
    }

    private void PutAway()
    {
        while (Lines.Count > AtMost)
        {
            _older.Add(Lines[0]);
            Lines.RemoveAt(0);
        }

        HasOlder = _older.Count > 0;
    }

    private static BongLine LineOf(AiTutorMessageDto message)
    {
        var line = new BongLine { IsMine = message.Role == AiTutorRole.User, Spoken = message.UsedVoiceInput };
        if (line.IsMine) line.Text = message.Content;
        else foreach (string sentence in TutorReplyReader.Sentences(message.Content)) line.Add(sentence);
        Fill(line, message);
        return line;
    }

    private static void Fill(BongLine line, AiTutorMessageDto message)
    {
        line.Id = message.Id;
        if (!line.IsMine && AiReporting.IsHidden(message.Id))
        {
            line.Hide();
            return;
        }

        line.Meaning = message.MeaningVi;
        line.Fix = message.Correction;
        line.Words = message.Words ?? [];
    }

    [RelayCommand]
    private async Task StartOverAsync()
    {
        if (_session is null || IsBusy) return;
        Hush();
        IsHandsFree = false;
        IsBusy = true;
        Notice = null;
        var before = _session.Id;
        try
        {
            // Gói thử mỗi ngày chỉ có một cuộc: máy chủ đưa lại đúng cuộc đang dở, phải nói ra kẻo nút như hỏng
            if (await StartAsync(fresh: true, HasMemory, _here.Token) && _session?.Id == before && _session.Messages.Any(m => m.Role == AiTutorRole.User))
                Notice = AppStrings.BongVanCuocNay;
        }
        catch (OperationCanceledException)
        {
            // Rời màn lúc đang mở cuộc mới: cuộc cũ vẫn còn
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---------------------------------------------------------------- Cửa

    private static bool Connected => Connectivity.Current.NetworkAccess is NetworkAccess.Internet or NetworkAccess.Local or NetworkAccess.ConstrainedInternet;

    private void Hear(AiTutorQuotaDto quota)
    {
        HasMemory = quota.HasBong;
        if (quota.MinimumAge > 0) MinimumAge = quota.MinimumAge;
        TurnsLeft = quota.TurnsRemainingToday is > 0 and <= 5 ? string.Format(AppStrings.BongConLuotFormat, quota.TurnsRemainingToday) : null;
    }

    private static BongDoor DoorOf(AiTutorQuotaDto quota) =>
        quota.TooYoung ? BongDoor.TooYoung
        : !quota.IsFeatureEnabled || quota.IsEmergencyDisabled ? BongDoor.Paused
        : quota.NeedsBirthYear ? BongDoor.BirthYear
        : quota.NeedsConsent ? BongDoor.Consent
        : quota.AppSpent ? BongDoor.AppTurns
        : quota.TurnsRemainingToday <= 0 ? BongDoor.MyTurns
        : quota.CanChat ? BongDoor.None : BongDoor.MyWeek;

    private void Close(BongDoor door, AiTutorQuotaDto? quota = null)
    {
        DoorText = door switch
        {
            BongDoor.SignIn => AppStrings.BongCanDangNhapMoTa,
            BongDoor.BirthYear => string.Format(AppStrings.BongCanTuoiMoTaFormat, MinimumAge),
            BongDoor.TooYoung => string.Format(AppStrings.BongChuaDuTuoiMoTaFormat, MinimumAge),
            BongDoor.Consent => OperatingSystem.IsAndroid() ? $"{AppStrings.BongXinPhepMoTa}\n\n{AppStrings.BongXinPhepMicro}" : AppStrings.BongXinPhepMoTa,
            BongDoor.MyTurns => AppStrings.BongHetLuotMoTa,
            BongDoor.MyWeek => quota?.NoticeVi ?? AppStrings.BongHetLuotMoTa,
            BongDoor.AppTurns => string.Format(AppStrings.BongCaAppHetMoTaFormat, (quota?.MoreAtUtc ?? NextPacificDay()).ToLocalTime().ToString("HH:mm")),
            BongDoor.Offline => AppStrings.BongMatMangMoTa,
            BongDoor.Paused => AppStrings.BongTamDungMoTa,
            _ => AppStrings.BongKhongMoLen
        };
        IsHandsFree = false;
        Door = door;
        Set(door is BongDoor.SignIn or BongDoor.BirthYear or BongDoor.Consent ? BongDoing.Idle : BongDoing.Asleep, door switch
        {
            BongDoor.SignIn or BongDoor.BirthYear or BongDoor.Consent => AppStrings.BongDangCho,
            _ => AppStrings.BongDangNgu
        });
    }

    private static DateTime NextPacificDay() => DateTime.UtcNow.Date.AddDays(DateTime.UtcNow.Hour >= 8 ? 1 : 0).AddHours(8);

    /// <summary>Lỗi của một lượt: việc cần người học làm gì đó thì mở màn riêng, còn lại là một dòng ngay trên ô nhập.</summary>
    private void Refuse(string? code, string? message, BongLine? line)
    {
        BongDoor door = code switch
        {
            "NOT_AUTHENTICATED" or "SESSION_EXPIRED" => BongDoor.SignIn,
            "AI_BIRTH_YEAR_REQUIRED" => BongDoor.BirthYear,
            "AGE_RESTRICTED" => BongDoor.TooYoung,
            "AI_CONSENT_REQUIRED" => BongDoor.Consent,
            "AI_DAILY_QUOTA_EXCEEDED" => BongDoor.MyTurns,
            "AI_PLAN_REQUIRED" => BongDoor.MyWeek,
            "AI_GLOBAL_BUDGET_CAP" => BongDoor.AppTurns,
            "AI_TUTOR_DISABLED" or "FEATURE_OFF" => BongDoor.Paused,
            "NETWORK_ERROR" when !Connected && line is null => BongDoor.Offline,
            _ => BongDoor.None
        };
        if (door != BongDoor.None)
        {
            Close(door);
            if (code == "AI_PLAN_REQUIRED" && UserMessageMapper.IsReadable(message)) DoorText = message!;
            return;
        }

        if (line is null && _session is null)
        {
            Close(BongDoor.Broken);
            return;
        }

        if (line is not null) line.IsBroken = true;
        IsHandsFree = false;
        Notice = code switch
        {
            "NETWORK_ERROR" => UserMessageMapper.Offline,
            "AI_STREAM_CUT" => AppStrings.BongDutGiuaCau,
            "AI_NETWORK_ERROR" or "AI_TIMEOUT" or "AI_PROVIDER_ERROR" => AppStrings.BongLoi,
            _ => UserMessageMapper.For(code, message, AppStrings.BongLoi)
        };
        Felt?.Invoke(BongFace.Sad);
        Rest();
    }

    [RelayCommand]
    private async Task KnockAsync()
    {
        if (Door is BongDoor.SignIn)
        {
            await AppShell.Main.GoToAsync("auth");
            return;
        }

        if (IsBusy) return;
        IsBusy = true;
        try
        {
            if (Door == BongDoor.Consent)
            {
                var agreed = await AiConsent.AgreeAsync();
                if (!agreed.IsSuccess)
                {
                    Notice = agreed.UserMessage(AppStrings.BongKhongMoLen);
                    return;
                }
            }

            Door = BongDoor.None;
            _session = null;
            await OpenAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Khai năm sinh rồi thử vào lại.</summary>
    public async Task TellBirthYearAsync(string? typed)
    {
        if (AiConsent.ReadBirthYear(typed) is not { } year)
        {
            Notice = AppStrings.BongNamSinhSai;
            return;
        }

        Notice = null;
        var saved = await AiConsent.SaveBirthYearAsync(year);
        if (saved.IsSuccess) await KnockAsync();
        else Notice = saved.UserMessage(AppStrings.BongKhongMoLen);
    }

    // ---------------------------------------------------------------- Nghe

    /// <summary>Bấm micro: mở, hoặc bỏ lượt đang nghe.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task MicAsync()
    {
        if (IsHearing)
        {
            IsHandsFree = false;
            Draft = string.Empty;
            await ears.CancelAsync();
            return;
        }

        if (Door != BongDoor.None || IsBusy) return;
        await ListenAsync();
    }

    private async Task ListenAsync()
    {
        long tapped = Stopwatch.GetTimestamp();
        _turn++;
        Hush();
        Notice = null;
        MicBlocked = false;
        _sendWhenHeard = false;
        Draft = string.Empty;
        (IsHearing, IsMicOpen) = (true, false);
        Set(BongDoing.Listening, AppStrings.BongDangMoMicro);
        haptic.Play(HapticEffect.Select);
        BongTimes.Note("mic-face", tapped);
        bool free = IsHandsFree;
        string locale = CanHearVietnamese && HearsVietnamese ? "vi-VN" : "en-US";
        SpeechRecognitionResult heard;
        try
        {
            heard = await ears.DictateAsync(new Dictation(locale, LongestTalk, UntilPause: free,
                OnOpen: () => Ui(() =>
                {
                    BongTimes.Note("mic-open", tapped);
                    if (!IsHearing) return;
                    IsMicOpen = true;
                    StateText = AppStrings.BongDangNghe;
                }),
                OnText: text => Ui(() =>
                {
                    if (IsHearing) Draft = text;
                }),
                OnLevel: level => Ui(() =>
                {
                    if (IsHearing) Level?.Invoke(level);
                }),
                OnRest: () => Ui(() =>
                {
                    if (!IsHearing) return;
                    IsMicOpen = false;
                    Set(BongDoing.Idle, AppStrings.BongChoGui);
                })), _here.Token);
        }
        catch (OperationCanceledException)
        {
            heard = new SpeechRecognitionResult(false, string.Empty, "CANCELLED");
        }

        (IsHearing, IsMicOpen) = (false, false);
        bool send = _sendWhenHeard || free;
        if (free) BongTimes.Tapped();
        _sendWhenHeard = false;
        if (heard.ErrorCode == "CANCELLED" || _here.IsCancellationRequested)
        {
            // Bị cắt ngang (bấm Hủy, có cuộc gọi, rời app) thì thôi rảnh tay, đừng để công tắc bật mà micro im
            if (free && !IsHearing) IsHandsFree = false;
            if (Doing == BongDoing.Listening || StateText == AppStrings.BongChoGui) Rest();
            return;
        }

        if (heard.IsSuccess && !string.IsNullOrWhiteSpace(heard.Transcript))
        {
            _freeSilences = 0;
            Draft = heard.Transcript.Trim();
            if (send) await SendAsync(Draft, spoken: true);
            else Set(BongDoing.Idle, AppStrings.BongChoGui);
            return;
        }

        MicBlocked = heard.PermissionDeniedPermanently;
        if (Draft.Length > 0 && send)
        {
            // Bộ nghe báo lỗi ở phút cuối nhưng chữ đã hiện: vẫn là câu của người học
            await SendAsync(Draft, spoken: true);
            return;
        }

        Rest();
        bool micTrouble = HeardWords.IsMicTrouble(heard) || heard.ErrorCode is "SPEECH_NETWORK" or "SPEECH_SERVICE_UNAVAILABLE" or "FALLBACK_MANUAL_INPUT";
        if (free && !micTrouble && ++_freeSilences < 3)
        {
            await ListenAsync();
            return;
        }

        if (free) IsHandsFree = false;
        _freeSilences = 0;
        Notice = micTrouble ? HeardWords.Why(heard, AppStrings.BongKhongNgheThay) : free ? AppStrings.GacMayVimLang : AppStrings.BongKhongNgheThay;
    }

    [RelayCommand]
    private void ToggleHandsFree()
    {
        IsHandsFree = !IsHandsFree;
        _freeSilences = 0;
        if (IsHandsFree)
        {
            if (Doing is BongDoing.Idle && Door == BongDoor.None && !IsHearing) Safely.Run(ListenAsync);
        }
        else if (IsHearing) _ = ears.CancelAsync();
    }

    [RelayCommand]
    private static void OpenMicSettings() => HeardWords.OpenMicSettings();

    // ---------------------------------------------------------------- Nói

    /// <summary>Nút Gửi: gửi chữ trong ô, hoặc kết thúc lượt nghe rồi gửi ngay câu vừa nói.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SendDraftAsync()
    {
        if (IsHearing)
        {
            _sendWhenHeard = true;
            BongTimes.Tapped();
            // Đổi mặt ngay lúc bấm, trước cả khi bộ nghe trả nốt chữ cuối
            Set(BongDoing.Thinking, AppStrings.BongDangNghi);
            BongTimes.Since("think");
            haptic.Play(HapticEffect.Tap);
            await ears.StopAsync();
            return;
        }

        if (string.IsNullOrWhiteSpace(Draft))
        {
            Notice = AppStrings.BongChuaNoiGi;
            return;
        }

        BongTimes.Tapped();
        await SendAsync(Draft, spoken: false);
    }

    [RelayCommand]
    private void UseHint(string? hint)
    {
        if (string.IsNullOrWhiteSpace(hint) || IsHearing) return;
        Draft = hint;
    }

    [RelayCommand]
    private Task ResendAsync(BongLine? line)
    {
        if (line is null || IsBusy || IsHearing) return Task.CompletedTask;
        // Lời đáp bị đứt cũng gửi lại bằng câu hỏi trước nó; mã cũ nên không bị trừ thêm lượt
        int at = Lines.IndexOf(line);
        var mine = line.IsMine ? line : Lines.Take(at).LastOrDefault(l => l.IsMine);
        if (mine is null) return Task.CompletedTask;
        // Bỏ từ câu hỏi đó trở xuống, chốt vị trí trước khi gỡ
        for (int from = Lines.IndexOf(mine); Lines.Count > from;) Lines.RemoveAt(Lines.Count - 1);
        BongTimes.Tapped();
        return SendAsync(mine.Text, mine.Spoken);
    }

    private async Task SendAsync(string text, bool spoken)
    {
        text = text.Trim();
        if (text.Length == 0 || IsBusy || Door != BongDoor.None) return;
        Notice = null;
        if (text.Length > AiTutorPolicyAndGuardEngine.MaxUserMessageLength)
        {
            Notice = AppStrings.BongQuaDai;
            Rest();
            return;
        }

        // Kiểm nhanh ở máy để báo ngay; máy chủ vẫn kiểm lại
        if (!BongPersona.NeedsCare(text) && AiTutorPolicyAndGuardEngine.ModerateInput(text) is { Outcome: not AiModerationOutcome.Allowed } refused)
        {
            Notice = refused.ReasonVi ?? AppStrings.NoiDungChuaPhuHop;
            Felt?.Invoke(BongFace.Shy);
            Rest();
            return;
        }

        IsBusy = true;
        int turn = ++_turn;
        Hush();
        PutAway();
        var mine = new BongLine { IsMine = true, Spoken = spoken };
        mine.Text = text;
        Lines.Add(mine);
        Hints.Clear();
        Draft = string.Empty;
        Set(BongDoing.Thinking, AppStrings.BongDangNghi);
        if (!spoken) BongTimes.Since("think");
        Grew?.Invoke();
        try
        {
            if (_session is null && !await WokenAsync())
            {
                // Màn báo lý do đã hiện; trả câu lại ô nhập để không mất công gõ
                Lines.Remove(mine);
                Draft = text;
                return;
            }

            await AskAsync(mine, spoken, turn);
        }
        catch (OperationCanceledException)
        {
            // Lệnh gọi từ nút bấm: để lọt ra ngoài là văng app
        }
        finally
        {
            if (turn == _turn) IsBusy = false;
        }

        if (turn == _turn && _saying is null && IsHandsFree && Door == BongDoor.None && Notice is null && !_here.IsCancellationRequested) Safely.Run(ListenAsync);
    }

    private async Task<bool> WokenAsync() => _opening is { } opening && await opening && _session is not null;

    private async Task AskAsync(BongLine mine, bool spoken, int number)
    {
        var here = _here.Token;
        if (_pending.Text != mine.Text) _pending = (mine.Text, Guid.NewGuid().ToString("N"));
        var reply = new BongLine { IsMine = false, IsDone = false };
        var saying = _saying = CancellationTokenSource.CreateLinkedTokenSource(here);
        var turn = IsMuted ? null : voice.BeginTurn(Voice, saying.Token);
        var pieces = new List<string>();
        var result = await Task.Run(() => TalkAsync(new SendAiTutorMessageRequest(mine.Text, spoken, _pending.Key)), CancellationToken.None);
        turn?.End();
        BongTimes.Since("done");
        // Các mẩu cuối còn nằm trong hàng của luồng giao diện
        await MainThread.InvokeOnMainThreadAsync(() => { });
        if (here.IsCancellationRequested && result.Value is null)
        {
            // Về màn hình chính hay quay lại lúc Bông đang nghĩ: để sẵn nút Gửi lại, mã cũ nên không mất thêm lượt
            (reply.Sentences.Count > 0 ? reply : mine).IsBroken = true;
            reply.IsDone = true;
            Grew?.Invoke();
            return;
        }

        if (result.Value is { } done)
        {
            _pending = (string.Empty, string.Empty);
            _session = done.Session;
            if (reply.Sentences.Count == 0) Show(reply, done.AssistantMessage.Content);
            Fill(reply, done.AssistantMessage);
            ShowHints(done.AssistantMessage.Hints);
            Hear(done.Quota);
            if (reply.Words.Count > 0 && !spoken && AiTutorViewModel.MixesVietnamese && MixedText.HasVietnamese(mine.Text)) await KeepMissingWordsAsync(reply.Words);
        }
        else
        {
            Refuse(result.ErrorCode, result.ErrorMessage, reply.Sentences.Count > 0 ? reply : mine);
        }

        reply.IsDone = true;
        Grew?.Invoke();

        // Nhận đủ rồi: từ đây người học nói hay gõ tiếp được ngay, không phải đợi Bông đọc xong
        IsBusy = false;
        if (turn is not null && reply.Sentences.Count > 0)
        {
            reply.IsPlaying = true;
            bool spoke = await turn.Finished;
            reply.IsPlaying = false;
            if (!spoke && !saying.IsCancellationRequested && !_warnedVoice && !gate.IsBackground)
            {
                _warnedVoice = true;
                Notice ??= AppStrings.BongMayThieuGiong;
            }
        }
        else if (IsHandsFree && reply.Text.Length > 0)
        {
            // Đang tắt tiếng thì chừa thời gian đọc bằng mắt rồi mới nghe
            await Task.Delay(Math.Clamp(reply.Text.Length * 60, 1200, 8000), here);
        }

        if (number != _turn || here.IsCancellationRequested) return;
        if (_saying == saying)
        {
            _saying = null;
            if (Door == BongDoor.None && Doing is BongDoing.Talking or BongDoing.Thinking) Rest();
        }

        if (result.Value is not null && DoorOf(result.Value.Quota) is var door and (BongDoor.AppTurns or BongDoor.MyTurns)) Close(door, result.Value.Quota);

        async Task<Result<AiTutorTurnResponse>> TalkAsync(SendAiTutorMessageRequest request)
        {
            try
            {
                return await api.StreamAiTutorMessageAsync(_session!.Id, request, Heard, here);
            }
            catch (OperationCanceledException)
            {
                return Result<AiTutorTurnResponse>.Failure("CANCELLED", string.Empty);
            }
            catch (Exception ex)
            {
                // Tầng mạng của Android ném lỗi Java khi đường truyền bị đóng lúc đang đọc dở
                System.Diagnostics.Trace.WriteLine(ex);
                return Result<AiTutorTurnResponse>.Failure("AI_STREAM_CUT", UserMessageMapper.Offline);
            }
        }

        // Chạy trên luồng nhận: câu đi thẳng tới bộ đọc, không đợi giao diện
        void Heard(AiTutorStreamEvent e)
        {
            switch (e.Type)
            {
                case AiTutorStreamEvent.Face:
                    BongTimes.Since("face");
                    Ui(() => Felt?.Invoke(BongFaces.Read(e.Text)));
                    break;
                case AiTutorStreamEvent.Say when e.Text is { Length: > 0 } sentence:
                    if (pieces.Count == 0) BongTimes.Since("first-say");
                    pieces.Add(sentence);
                    turn?.Say(sentence);
                    Ui(() => Show(reply, sentence));
                    break;
                case AiTutorStreamEvent.Meaning:
                    Ui(() => reply.Meaning = e.Text);
                    break;
                case AiTutorStreamEvent.Done:
                    BongTimes.Server(e.Timings);
                    break;
            }
        }
    }

    private void Show(BongLine reply, string sentence)
    {
        reply.Add(sentence);
        if (reply.Sentences.Count == 1)
        {
            Lines.Add(reply);
            BongTimes.Since("shown");
            Set(BongDoing.Talking, IsMuted ? AppStrings.BongDangNoi : AppStrings.ChamDeNgatLoi);
        }

        Grew?.Invoke();
    }

    /// <summary>Chạm vào Bông: đang nói thì im, đang nghe thì gửi luôn, còn lại thì Bông vui.</summary>
    [RelayCommand]
    private async Task PokeAsync()
    {
        if (Doing == BongDoing.Talking) Hush();
        else if (IsHearing) await SendDraftAsync();
    }

    /// <summary>Đọc lại một lời; đang đọc thì dừng.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task PlayAsync(BongLine? line) => line is null ? Task.CompletedTask : PlayAsync(line, _here.Token);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task PlaySlowlyAsync(BongLine? line) => line is null ? Task.CompletedTask : PlayAsync(line, _here.Token, 0.6);

    private async Task PlayAsync(BongLine line, CancellationToken ct, double rate = 1)
    {
        if (IsHearing || (IsMuted && Lines.LastOrDefault() == line && line.Sentences.Count > 0 && Lines.Count == 1)) return;
        bool stop = line.IsPlaying;
        Hush();
        if (stop) return;
        var saying = _saying = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var turn = voice.BeginTurn(rate < 1 ? Voice with { Rate = rate, Pitch = 1.1 } : Voice, saying.Token);
        foreach (string sentence in line.IsMine ? [line.Text] : line.Sentences) turn.Say(sentence);
        turn.End();
        line.IsPlaying = true;
        if (!IsBusy) Set(BongDoing.Talking, AppStrings.ChamDeNgatLoi);
        bool spoke = await turn.Finished;
        line.IsPlaying = false;
        if (!spoke && !saying.IsCancellationRequested) Notice ??= AppStrings.BongMayThieuGiong;
        if (_saying != saying) return;
        _saying = null;
        if (!IsBusy && Doing == BongDoing.Talking) Rest();
    }

    /// <summary>Báo câu này không ổn; gửi được thì ẩn nó đi.</summary>
    public async Task ReportAsync(BongLine line)
    {
        if (line.Id is not { } id || line.IsHidden || !await AiReporting.AskAsync(id)) return;
        if (line.IsPlaying) Hush();
        line.Hide();
    }

    private void Hush()
    {
        _saying?.Cancel();
        _saying = null;
        voice.Stop();
        if (Doing == BongDoing.Talking) Rest();
    }

    // ---------------------------------------------------------------- Từ mới

    [RelayCommand]
    private async Task KeepWordAsync(AiTutorWordDto? word)
    {
        if (word is null) return;
        int added = await SaveAsync([word]);
        IPlatformApplication.Current!.Services.GetRequiredService<IVfOverlayService>().Toast(string.Format(added > 0 ? AppStrings.BongVuaLuuFormat : AppStrings.BongDaCoTheFormat, word.Word));
    }

    private async Task KeepMissingWordsAsync(IReadOnlyList<AiTutorWordDto> words)
    {
        await learner.CountAsync(LearnerFeatures.MixedChat, finished: true);
        await SaveAsync(words);
    }

    private Task<int> SaveAsync(IReadOnlyList<AiTutorWordDto> words) =>
        learning.AddVocabularyToLearnedDeckAsync(words.Select(w => new VocabularyItemDto(w.Word, w.MeaningVi, string.Empty, string.Empty)));

    // ---------------------------------------------------------------- Chung

    private void ShowHints(IReadOnlyList<string>? hints)
    {
        Hints.Clear();
        foreach (string hint in hints ?? []) Hints.Add(hint);
    }

    private void Rest()
    {
        if (Door == BongDoor.None) Set(BongDoing.Idle, AppStrings.BongDangCho);
    }

    private void Set(BongDoing doing, string text) => (Doing, StateText) = (doing, text);

    private static void Ui(Action work) => MainThread.BeginInvokeOnMainThread(work);
}
