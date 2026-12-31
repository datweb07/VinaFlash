using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.ViewModels;

public sealed partial class PrivacyComplianceViewModel : BaseViewModel
{
    private static readonly JsonSerializerOptions PrettyJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly IApiClient _apiClient;
    private readonly IHapticFeedbackService _haptic;

    public ObservableCollection<PrivacyPolicySectionDto> PolicySections { get; } = new();

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isOffline;

    [ObservableProperty]
    private string _policyVersionText = PrivacyAndModerationPolicy.CurrentPolicyVersion;

    [ObservableProperty]
    private string _monetizationStatusText = PrivacyAndModerationPolicy.MonetizationStatusNote;

    [ObservableProperty]
    private string _birthYearText = string.Empty;

    [ObservableProperty]
    private bool _isUnder16;

    [ObservableProperty]
    private bool _microphoneConsentGranted;

    [ObservableProperty]
    private bool _aiTutorConsentGranted;

    [ObservableProperty]
    private bool _analyticsConsentGranted;

    [ObservableProperty]
    private bool _hasPendingDeletion;

    [ObservableProperty]
    private string _deletionScheduleText = string.Empty;

    [ObservableProperty]
    private string _deletionReason = string.Empty;

    [ObservableProperty]
    private string _deletionConfirmPhrase = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    private readonly LocalEraser _eraser;

    public PrivacyComplianceViewModel(IApiClient apiClient, IHapticFeedbackService haptic, LocalEraser eraser)
    {
        _eraser = eraser;
        _apiClient = apiClient;
        _haptic = haptic;
        Title = AppStrings.QuyenRiengTuDuLieu;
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

            var policyRes = await _apiClient.GetPrivacyPolicyAsync();
            var policy = policyRes.IsSuccess && policyRes.Value is not null
                ? policyRes.Value
                : PrivacyAndModerationPolicy.GetPolicyDocument();

            PolicyVersionText = string.Format(AppStrings.PhienBanChinhSachHieuLucFormat, policy.Version, policy.EffectiveDate);
            MonetizationStatusText = policy.MonetizationNote;
            PolicySections.Clear();
            foreach (var sec in policy.Sections)
            {
                PolicySections.Add(sec);
            }

            var statusRes = await _apiClient.GetPrivacyStatusAsync();
            if (!statusRes.IsSuccess || statusRes.Value is null)
            {
                IsOffline = statusRes.ErrorCode == "NETWORK_ERROR";
                if (IsOffline)
                {
                    StatusMessage = AppStrings.DangKhongCoMangDayLa;
                }
                else
                {
                    ErrorMessage = statusRes.UserMessage(AppStrings.VuiLongDangNhapDeQuan);
                }
                return;
            }

            ApplyStatus(statusRes.Value);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task SaveConsentsAsync()
    {
        if (IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        int? parsedBirthYear = null;
        if (!string.IsNullOrWhiteSpace(BirthYearText))
        {
            if (!int.TryParse(BirthYearText.Trim(), out int year))
            {
                ErrorMessage = AppStrings.NamSinhPhaiLa4Chu;
                return;
            }
            parsedBirthYear = year;
        }

        try
        {
            IsBusy = true;
            _haptic.Play(HapticEffect.Tap);

            var res = await _apiClient.UpdatePrivacyConsentsAsync(new UpdateConsentsRequest(
                BirthYear: parsedBirthYear,
                AcceptCurrentPolicy: true,
                MicrophoneConsentGranted: MicrophoneConsentGranted,
                AiTutorConsentGranted: AiTutorConsentGranted,
                AnalyticsConsentGranted: AnalyticsConsentGranted,
                AiConsentVersion: AiTutorConsentGranted ? PrivacyAndModerationPolicy.AiConsentVersion : null));

            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.UserMessage(AppStrings.KhongTheLuuCaiDatQuyen);
                return;
            }

            ApplyStatus(res.Value);
            StatusMessage = res.Value.IsUnder16
                ? AppStrings.DaLuuViTaiKhoanDuoi
                : AppStrings.DaLuuCaiDatDongY;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ExportDataAsync()
    {
        if (IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        try
        {
            IsBusy = true;
            _haptic.Play(HapticEffect.Tap);

            var res = await _apiClient.ExportMyPersonalDataAsync();
            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.UserMessage(AppStrings.KhongTheXuatDuLieuCa);
                return;
            }

            string json = JsonSerializer.Serialize(res.Value, PrettyJson);
            string filePath = Path.Combine(AppFolders.Cache, $"vinaflash_my_data_{DateTime.UtcNow:yyyyMMdd_HHmm}.json");
            await File.WriteAllTextAsync(filePath, json);

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = AppStrings.BanSaoDuLieuCaNhan,
                File = new ShareFile(filePath)
            });

            StatusMessage = AppStrings.DaXuatVaMoChiaSe;
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.LoiKhiXuatDuLieuBan);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RequestDeletionAsync()
    {
        if (IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        try
        {
            IsBusy = true;
            _haptic.Play(HapticEffect.Tap);

            var res = await _apiClient.RequestAccountDeletionAsync(
                new RequestAccountDeletionRequest(DeletionReason.Trim(), DeletionConfirmPhrase.Trim()));

            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.UserMessage(AppStrings.KhongTheGuiYeuCauXoa);
                return;
            }

            DeletionConfirmPhrase = string.Empty;
            ApplyStatus(res.Value);
            StatusMessage = AppStrings.DaTiepNhanYeuCauXoa;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CancelDeletionAsync()
    {
        if (IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        try
        {
            IsBusy = true;
            _haptic.Play(HapticEffect.Tap);

            var res = await _apiClient.CancelAccountDeletionAsync();
            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.UserMessage(AppStrings.KhongTheHuyYeuCauXoa);
                return;
            }

            ApplyStatus(res.Value);
            StatusMessage = AppStrings.DaHuyYeuCauXoaTai;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyStatus(PrivacyComplianceStatusDto status)
    {
        BirthYearText = status.BirthYear?.ToString() ?? string.Empty;
        IsUnder16 = status.IsUnder16;
        MicrophoneConsentGranted = status.MicrophoneConsentGranted;
        AiTutorConsentGranted = status.AiTutorConsentGranted;
        AnalyticsConsentGranted = status.AnalyticsConsentGranted;
        MonetizationStatusText = status.MonetizationStatus;

        HasPendingDeletion = status.ScheduledAnonymizationAtUtc.HasValue;
        DeletionScheduleText = status.ScheduledAnonymizationAtUtc.HasValue
            ? string.Format(AppStrings.TaiKhoanDuKienDuocAnFormat, status.ScheduledAnonymizationAtUtc.Value.ToLocalTime())
            : string.Empty;
        _ = _eraser.HearAsync(status.ScheduledAnonymizationAtUtc);
    }
}
