using VinaFlash.Mobile.Services.Speaking;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Characters;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Speaking;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.ViewModels;

public sealed class AiTutorMessageItem
{
    public Guid Id { get; init; }
    public bool IsUser { get; init; }
    public bool IsAssistant => !IsUser;

    /// <summary>Câu của AI còn nghe và báo được; câu đã báo thì chỉ còn dòng chữ thay thế.</summary>
    public bool CanAct => IsAssistant && !IsHidden;
    public bool IsHidden { get; init; }
    public string SenderLabel { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public bool UsedVoiceInput { get; init; }
    public bool HasCorrection => Correction is not null;
    public AiTutorCorrectionDto? Correction { get; init; }
    public IReadOnlyList<AiTutorWordDto> Words { get; init; } = [];

    /// <summary>Tin của mình lùi vào bên trái, của bạn kia lùi vào bên phải: liếc là biết ai nói.</summary>
    public Thickness Inset => IsUser ? new Thickness(40, 0, 0, 0) : new Thickness(0, 0, 40, 0);
    public string TimeText { get; init; } = string.Empty;
}

public sealed partial class AiTutorViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ITextToSpeechService _tts;
    private readonly ISpeechRecognizer _speechRecognizer;
    private readonly IHapticFeedbackService _haptic;
    private readonly ILocalLearningRepository _learning;

    public ObservableCollection<AiTutorScenarioDto> Scenarios { get; } = new();
    public ObservableCollection<AiTutorMessageItem> Messages { get; } = new();
    public ObservableCollection<string> DrillOptions { get; } = new();

    /// <summary>Câu có thể nói tiếp, chạm là điền vào ô nhập.</summary>
    public ObservableCollection<string> Hints { get; } = new();

    /// <summary>Bạn đồng hành đang nói chuyện cùng.</summary>
    [ObservableProperty]
    private CastMember _partner = Cast.Com;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPlans))]
    private bool _canChat = true;

    [ObservableProperty]
    private bool _canCall;

    /// <summary>Hết cuộc thử của tuần: chỉ đường tới trang gói, không chặn gì khác.</summary>
    public bool ShowPlans => !CanChat && Plans.Sells;

    private static Services.Plans.PlanStore Plans => IPlatformApplication.Current!.Services.GetRequiredService<Services.Plans.PlanStore>();

    /// <summary>Người học muốn gọi; trang mở màn gọi thoại.</summary>
    public event Action? CallRequested;

    /// <summary>Vừa rời một cuộc trò chuyện đã nói ít nhất một câu.</summary>
    public event Action<AiTutorSessionDto>? Finished;

    /// <summary>Vừa có tin hoặc bài luyện mới ở cuối trang.</summary>
    public event Action? Updated;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isOffline;

    [ObservableProperty]
    private bool _isFeatureAvailable;

    [ObservableProperty]
    private string _quotaBannerText = AppStrings.DangKiemTraTrangThaiAi;

    [ObservableProperty]
    private AiTutorSessionDto? _activeSession;

    [ObservableProperty]
    private bool _hasActiveSession;

    /// <summary>Phiên đã có câu được góp ý thì mới có lỗi để luyện.</summary>
    [ObservableProperty]
    private bool _hasCorrections;

    [ObservableProperty]
    private string _activePersonaHeader = string.Empty;

    [ObservableProperty]
    private string _draftMessage = string.Empty;

    [ObservableProperty]
    private bool _usedVoiceForDraft;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MicText), nameof(ShowMicLevel))]
    private bool _isListeningVoice;

    /// <summary>Độ to của giọng đang nghe, 0 tới 1. Chỉ Windows vẽ ra.</summary>
    [ObservableProperty]
    private double _micLevel;

    public bool ShowMicLevel => HeardWords.WordsOnly && IsListeningVoice;

    /// <summary>Quyền micro đang tắt trong Windows: hiện nút mở đúng trang cài đặt.</summary>
    [ObservableProperty]
    private bool _micBlocked;

    [RelayCommand]
    private void OpenMicSettings() => HeardWords.OpenMicSettings();

    /// <summary>Rời trang thì micro đóng ngay.</summary>
    public void StopListening()
    {
        if (IsListeningVoice) _ = _speechRecognizer.CancelAsync();
    }

    /// <summary>Máy không nghe được người nói thì không có nút Micro.</summary>
    public bool CanSpeak => _speechRecognizer.IsNativeSpeechSupported;

    public string MicText => IsListeningVoice ? AppStrings.DungNghe : AppStrings.Micro;

    [ObservableProperty]
    private bool _isSending;

    [ObservableProperty]
    private AiTutorPracticeDrillDto? _activeDrill;

    [ObservableProperty]
    private bool _hasActiveDrill;

    [ObservableProperty]
    private string _drillFeedbackText = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public AiTutorViewModel(
        IApiClient apiClient,
        ITextToSpeechService tts,
        ISpeechRecognizer speechRecognizer,
        IHapticFeedbackService haptic,
        ILocalLearningRepository learning)
    {
        _apiClient = apiClient;
        _tts = tts;
        _speechRecognizer = speechRecognizer;
        _haptic = haptic;
        _learning = learning;
        Title = AppStrings.AiGiaSuNhapVai;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsLoading) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;
        IsOffline = false;

        try
        {
            IsLoading = true;
            var statusRes = await _apiClient.GetAiTutorStatusAsync();
            var scenariosRes = await _apiClient.GetAiTutorScenariosAsync();

            Scenarios.Clear();
            var list = scenariosRes.IsSuccess && scenariosRes.Value is { Count: > 0 }
                ? scenariosRes.Value
                : AiTutorPolicyAndGuardEngine.GetScenarios();
            foreach (var s in list)
            {
                Scenarios.Add(s);
            }

            if (!statusRes.IsSuccess || statusRes.Value is null)
            {
                IsOffline = statusRes.ErrorCode == "NETWORK_ERROR";
                IsFeatureAvailable = false;
                QuotaBannerText = IsOffline
                    ? AppStrings.AiGiaSuCanCoMang
                    : (statusRes.UserMessage(AppStrings.KhongTheKiemTraTrangThai));
                return;
            }

            ApplyQuota(statusRes.Value);
        }
        catch (Exception ex)
        {
            IsOffline = true;
            IsFeatureAvailable = false;
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTaiDuocAiGiaSu);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task StartScenarioAsync(AiTutorScenarioDto? scenario)
    {
        if (scenario is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        if (!IsFeatureAvailable || !CanChat)
        {
            ErrorMessage = QuotaBannerText;
            return;
        }

        try
        {
            IsBusy = true;
            _haptic.Play(HapticEffect.Tap);

            var res = await Services.AiConsent.WithAsync(() => _apiClient.StartAiTutorSessionAsync(
                new StartAiTutorSessionRequest(scenario.Code, scenario.DefaultCefrLevel, Partner.Code)));
            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.UserMessage(AppStrings.KhongTheBatDauPhienHoi);
                return;
            }

            BindSession(res.Value);
            ActiveDrill = null;
            HasActiveDrill = false;
            DrillFeedbackText = string.Empty;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void LeaveSession()
    {
        var done = ActiveSession;
        ActiveSession = null;
        HasActiveSession = false;
        Messages.Clear();
        ActiveDrill = null;
        HasActiveDrill = false;
        DrillFeedbackText = string.Empty;
        DraftMessage = string.Empty;
        Hints.Clear();
        if (done is { TurnCount: > 0 }) Finished?.Invoke(done);
    }

    [RelayCommand]
    private void Call() => CallRequested?.Invoke();

    [RelayCommand]
    private void UseHint(string? hint)
    {
        if (string.IsNullOrWhiteSpace(hint)) return;
        DraftMessage = hint;
        UsedVoiceForDraft = false;
    }

    [RelayCommand]
    private Task OpenPlansAsync() => AppShell.Main.GoToAsync("plans");

    [RelayCommand]
    private async Task SaveWordAsync(AiTutorWordDto? word)
    {
        if (word is null) return;
        int added = await SaveWordsAsync([word]);
        StatusMessage = string.Format(added > 0 ? AppStrings.DaThemVaoBoTheTuFormat : AppStrings.DaCoSanTrongBoTheFormat, word.Word);
    }

    /// <summary>Lưu từ vào bộ thẻ đã học, từ nào có rồi thì thôi. Trả về số từ mới.</summary>
    public Task<int> SaveWordsAsync(IReadOnlyList<AiTutorWordDto> words) =>
        _learning.AddVocabularyToLearnedDeckAsync(words.Select(w => new VocabularyItemDto(w.Word, w.MeaningVi, string.Empty, string.Empty)));

    [RelayCommand(AllowConcurrentExecutions = HeardWords.CanStop)]
    private async Task SpeakVoiceInputAsync()
    {
        if (IsListeningVoice)
        {
            if (HeardWords.StopKeepsWords)
            {
                await _speechRecognizer.StopAsync();
                return;
            }

            await _speechRecognizer.CancelAsync();
            IsListeningVoice = false;
            return;
        }

        if (!_speechRecognizer.IsNativeSpeechSupported)
        {
            StatusMessage = AppStrings.ThietBiNayChuaHoTro;
            return;
        }

        ErrorMessage = null;
        StatusMessage = HeardWords.WordsOnly ? AppStrings.DangMoMicro : AppStrings.DangNgheGiongTiengAnhCua;
        IsListeningVoice = true;
        MicBlocked = false;

        try
        {
            var stt = await _speechRecognizer.RecognizeOnceAsync("en-US", timeoutSeconds: 10, HeardWords.WordsOnly ? level => MainThread.BeginInvokeOnMainThread(() =>
            {
                if (!IsListeningVoice) return;
                StatusMessage = AppStrings.DangNgheGiongTiengAnhCua;
                MicLevel = level;
            }) : null);
            MicBlocked = HeardWords.WordsOnly && stt.PermissionDeniedPermanently;
            if (stt.IsSuccess && !string.IsNullOrWhiteSpace(stt.Transcript))
            {
                DraftMessage = stt.Transcript.Trim();
                UsedVoiceForDraft = true;
                StatusMessage = AppStrings.DaNhanGiongNoiBanCo;
            }
            else
            {
                StatusMessage = UserMessageMapper.For(null, stt.ErrorMessage, AppStrings.ChuaNgheRoBanCoThe);
            }
        }
        finally
        {
            IsListeningVoice = false;
        }
    }

    [RelayCommand]
    private async Task SendMessageAsync()
    {
        if (await SayAsync(DraftMessage, UsedVoiceForDraft) is null) return;
        DraftMessage = string.Empty;
        UsedVoiceForDraft = false;
    }

    // Mất mạng giữa chừng rồi gửi lại đúng câu đó thì dùng lại mã cũ, không bị trừ hai lượt
    private (string Text, string Key) _pending = (string.Empty, string.Empty);

    /// <summary>Gửi một câu, trả về câu đáp; null là không gửi được và lý do đã hiện trên trang.</summary>
    public async Task<AiTutorMessageDto?> SayAsync(string text, bool spoken)
    {
        text = text.Trim();
        if (ActiveSession is null || IsSending || text.Length == 0) return null;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        // Kiểm duyệt nhanh phía client trước khi gửi để phản hồi tức thì (Server vẫn là nguồn kiểm duyệt cuối)
        var localCheck = AiTutorPolicyAndGuardEngine.ModerateInput(text);
        if (localCheck.Outcome != AiModerationOutcome.Allowed)
        {
            ErrorMessage = localCheck.ReasonVi ?? AppStrings.NoiDungChuaPhuHop;
            return null;
        }

        try
        {
            IsSending = true;
            _haptic.Play(HapticEffect.Tap);
            if (_pending.Text != text) _pending = (text, Guid.NewGuid().ToString("N"));
            var res = await _apiClient.SendAiTutorMessageAsync(ActiveSession.Id, new SendAiTutorMessageRequest(text, spoken, _pending.Key));
            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.UserMessage(AppStrings.KhongTheGuiTinNhanLuc);
                return null;
            }

            _pending = (string.Empty, string.Empty);
            BindSession(res.Value.Session);
            ApplyQuota(res.Value.Quota);
            if (res.Value.GeneratedPracticeDrill is not null) BindDrill(res.Value.GeneratedPracticeDrill);
            if (!spoken && MixesVietnamese && MixedText.HasVietnamese(text)) await KeepMissingWordsAsync(res.Value.AssistantMessage.Words ?? []);
            return res.Value.AssistantMessage;
        }
        finally
        {
            IsSending = false;
        }
    }

    public static bool MixesVietnamese => IPlatformApplication.Current!.Services.GetRequiredService<Services.Learner.LearnerGate>().IsOn(LearnerFeatures.MixedChat);

    /// <summary>Chỗ phải chen tiếng Việt chính là chỗ thiếu từ: lưu luôn vào thẻ để Dạy Nghé và ôn tập gặp lại.</summary>
    private async Task KeepMissingWordsAsync(IReadOnlyList<AiTutorWordDto> words)
    {
        await IPlatformApplication.Current!.Services.GetRequiredService<ILearnerStore>().CountAsync(LearnerFeatures.MixedChat, finished: words.Count > 0);
        if (words.Count > 0 && await SaveWordsAsync(words) > 0) StatusMessage = string.Format(AppStrings.DaLuuTuBanThieuFormat, string.Join(", ", words.Select(w => w.Word)));
    }

    [RelayCommand]
    private async Task PlayAssistantTtsAsync(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        try
        {
            await _tts.SpeakAsAsync(text, Partner);
        }
        catch
        {
            // Bỏ qua nếu thiết bị chưa có engine TTS
        }
    }

    [RelayCommand]
    private async Task RequestPracticeDrillAsync()
    {
        if (ActiveSession is null || IsBusy) return;
        ErrorMessage = null;
        try
        {
            IsBusy = true;
            var res = await _apiClient.GenerateAiTutorPracticeDrillAsync(ActiveSession.Id);
            if (!res.IsSuccess || res.Value is null)
            {
                StatusMessage = res.UserMessage(AppStrings.PhienNayChuaCoLoiNao);
                return;
            }

            BindDrill(res.Value);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void AnswerDrill(string? option)
    {
        if (ActiveDrill is null || string.IsNullOrWhiteSpace(option)) return;

        bool isCorrect = string.Equals(option.Trim(), ActiveDrill.CorrectAnswer.Trim(), StringComparison.OrdinalIgnoreCase);
        if (isCorrect)
        {
            _haptic.Play(HapticEffect.Success);
            DrillFeedbackText = string.Format(AppStrings.ChinhXacFormat, ActiveDrill.ExplanationVi);
        }
        else
        {
            _haptic.Play(HapticEffect.Tap);
            DrillFeedbackText = string.Format(AppStrings.ChuaDungLamGoiYChuanFormat, ActiveDrill.CorrectAnswer, ActiveDrill.ExplanationVi);
        }
    }

    private void ApplyQuota(AiTutorQuotaDto quota)
    {
        IsFeatureAvailable = AiTutorPolicyAndGuardEngine.IsTutorAvailable(quota.IsFeatureEnabled, quota.IsEmergencyDisabled);
        QuotaBannerText = quota.NoticeVi;
        CanChat = quota.CanChat;
        CanCall = quota.CanCall && _speechRecognizer.IsNativeSpeechSupported;
    }

    private void BindSession(AiTutorSessionDto session)
    {
        ActiveSession = session;
        HasActiveSession = true;
        ActivePersonaHeader = $"{session.PersonaName} · {session.ScenarioTitle} ({session.CefrLevel})";

        Messages.Clear();
        // Máy chủ bản cũ trả mỗi tin hai lần sau khi gửi
        foreach (var msg in session.Messages.DistinctBy(m => m.Id))
        {
            bool isUser = msg.Role == AiTutorRole.User, hidden = !isUser && Services.AiReporting.IsHidden(msg.Id);
            Messages.Add(new AiTutorMessageItem
            {
                Id = msg.Id,
                IsUser = isUser,
                SenderLabel = isUser ? (msg.UsedVoiceInput ? AppStrings.BanGiongNoi : AppStrings.Ban) : session.PersonaName,
                IsHidden = hidden,
                Content = hidden ? AppStrings.BaoAiDaAn : msg.Content,
                UsedVoiceInput = msg.UsedVoiceInput,
                Correction = hidden ? null : msg.Correction,
                Words = hidden ? [] : msg.Words ?? [],
                TimeText = msg.CreatedAtUtc.ToLocalTime().ToString("HH:mm")
            });
        }

        Partner = Cast.All.FirstOrDefault(c => c.Name == session.PersonaName) ?? Partner;
        Hints.Clear();
        foreach (string hint in session.Messages.LastOrDefault(m => m.Role == AiTutorRole.Assistant)?.Hints ?? []) Hints.Add(hint);

        HasCorrections = Messages.Any(m => m.HasCorrection);
        Updated?.Invoke();
    }

    /// <summary>Báo một câu AI viết; gửi được thì câu đó ẩn đi.</summary>
    [RelayCommand]
    private async Task ReportAiAsync(AiTutorMessageItem? said)
    {
        if (said is not { CanAct: true } || !await Services.AiReporting.AskAsync(said.Id)) return;
        _tts.Stop();
        if (ActiveSession is { } session) BindSession(session);
    }

    private void BindDrill(AiTutorPracticeDrillDto drill)
    {
        ActiveDrill = drill;
        HasActiveDrill = true;
        DrillFeedbackText = string.Empty;
        DrillOptions.Clear();
        foreach (var opt in drill.Options)
        {
            DrillOptions.Add(opt);
        }

        Updated?.Invoke();
    }
}
