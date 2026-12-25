using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.AiTutor;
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
    public string SenderLabel { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public bool UsedVoiceInput { get; init; }
    public bool HasCorrection => Correction is not null;
    public AiTutorCorrectionDto? Correction { get; init; }
    public string TimeText { get; init; } = string.Empty;
}

public sealed partial class AiTutorViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ITextToSpeechService _tts;
    private readonly ISpeechRecognizer _speechRecognizer;
    private readonly IHapticFeedbackService _haptic;

    public ObservableCollection<AiTutorScenarioDto> Scenarios { get; } = new();
    public ObservableCollection<AiTutorMessageItem> Messages { get; } = new();
    public ObservableCollection<string> DrillOptions { get; } = new();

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
    [NotifyPropertyChangedFor(nameof(MicText))]
    private bool _isListeningVoice;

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
        IHapticFeedbackService haptic)
    {
        _apiClient = apiClient;
        _tts = tts;
        _speechRecognizer = speechRecognizer;
        _haptic = haptic;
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

        if (!IsFeatureAvailable)
        {
            ErrorMessage = QuotaBannerText;
            return;
        }

        try
        {
            IsBusy = true;
            _haptic.Play(HapticEffect.Tap);

            var res = await _apiClient.StartAiTutorSessionAsync(
                new StartAiTutorSessionRequest(scenario.Code, scenario.DefaultCefrLevel));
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
        ActiveSession = null;
        HasActiveSession = false;
        Messages.Clear();
        ActiveDrill = null;
        HasActiveDrill = false;
        DrillFeedbackText = string.Empty;
        DraftMessage = string.Empty;
    }

    [RelayCommand]
    private async Task SpeakVoiceInputAsync()
    {
        if (IsListeningVoice)
        {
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
        StatusMessage = AppStrings.DangNgheGiongTiengAnhCua;
        IsListeningVoice = true;

        try
        {
            var stt = await _speechRecognizer.RecognizeOnceAsync("en-US", timeoutSeconds: 10);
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
        if (ActiveSession is null || IsSending || string.IsNullOrWhiteSpace(DraftMessage)) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        // Kiểm duyệt nhanh phía client trước khi gửi để phản hồi tức thì (Server vẫn là nguồn kiểm duyệt cuối)
        var localCheck = AiTutorPolicyAndGuardEngine.ModerateInput(DraftMessage);
        if (localCheck.Outcome != AiModerationOutcome.Allowed)
        {
            ErrorMessage = localCheck.ReasonVi ?? AppStrings.NoiDungChuaPhuHop;
            return;
        }

        try
        {
            IsSending = true;
            _haptic.Play(HapticEffect.Tap);
            string idemKey = Guid.NewGuid().ToString("N");

            var res = await _apiClient.SendAiTutorMessageAsync(
                ActiveSession.Id,
                new SendAiTutorMessageRequest(DraftMessage.Trim(), UsedVoiceForDraft, idemKey));

            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.UserMessage(AppStrings.KhongTheGuiTinNhanLuc);
                return;
            }

            DraftMessage = string.Empty;
            UsedVoiceForDraft = false;

            BindSession(res.Value.Session);
            ApplyQuota(res.Value.Quota);

            if (res.Value.GeneratedPracticeDrill is not null)
            {
                BindDrill(res.Value.GeneratedPracticeDrill);
            }
        }
        finally
        {
            IsSending = false;
        }
    }

    [RelayCommand]
    private async Task PlayAssistantTtsAsync(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        try
        {
            await _tts.SpeakAsync(text);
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
            bool isUser = msg.Role == AiTutorRole.User;
            Messages.Add(new AiTutorMessageItem
            {
                Id = msg.Id,
                IsUser = isUser,
                SenderLabel = isUser ? (msg.UsedVoiceInput ? AppStrings.BanGiongNoi : AppStrings.Ban) : session.PersonaName,
                Content = msg.Content,
                UsedVoiceInput = msg.UsedVoiceInput,
                Correction = msg.Correction,
                TimeText = msg.CreatedAtUtc.ToLocalTime().ToString("HH:mm")
            });
        }

        HasCorrections = Messages.Any(m => m.HasCorrection);
        Updated?.Invoke();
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
