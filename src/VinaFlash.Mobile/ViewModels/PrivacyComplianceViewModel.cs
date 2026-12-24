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

    public PrivacyComplianceViewModel(IApiClient apiClient, IHapticFeedbackService haptic)
    {
        _apiClient = apiClient;
        _haptic = haptic;
        Title = "Quyền riêng tư & Dữ liệu";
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

            PolicyVersionText = $"Phiên bản chính sách: {policy.Version} (Hiệu lực: {policy.EffectiveDate})";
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
                    StatusMessage = "Đang ngoại tuyến - hiển thị bản Chính sách bảo mật lưu sẵn trên máy.";
                }
                else
                {
                    ErrorMessage = statusRes.ErrorMessage ?? "Vui lòng đăng nhập để quản lý quyền riêng tư tài khoản.";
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
                ErrorMessage = "Năm sinh phải là 4 chữ số hợp lệ (ví dụ: 2005).";
                return;
            }
            parsedBirthYear = year;
        }

        try
        {
            IsBusy = true;
            _haptic.TriggerClick();

            var res = await _apiClient.UpdatePrivacyConsentsAsync(new UpdateConsentsRequest(
                BirthYear: parsedBirthYear,
                AcceptCurrentPolicy: true,
                MicrophoneConsentGranted: MicrophoneConsentGranted,
                AiTutorConsentGranted: AiTutorConsentGranted,
                AnalyticsConsentGranted: AnalyticsConsentGranted));

            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.ErrorMessage ?? "Không thể lưu cài đặt quyền riêng tư.";
                return;
            }

            ApplyStatus(res.Value);
            StatusMessage = res.Value.IsUnder16
                ? "Đã lưu! Vì tài khoản dưới 16 tuổi, hồ sơ đã tự động chuyển sang Riêng tư và tắt Xã hội/AI để bảo vệ an toàn."
                : "Đã lưu cài đặt đồng ý & cổng tuổi thành công.";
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
            _haptic.TriggerClick();

            var res = await _apiClient.ExportMyPersonalDataAsync();
            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.ErrorMessage ?? "Không thể xuất dữ liệu cá nhân lúc này.";
                return;
            }

            string json = JsonSerializer.Serialize(res.Value, PrettyJson);
            string filePath = Path.Combine(FileSystem.CacheDirectory, $"vinaflash_my_data_{DateTime.UtcNow:yyyyMMdd_HHmm}.json");
            await File.WriteAllTextAsync(filePath, json);

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Bản sao dữ liệu cá nhân VinaFlash",
                File = new ShareFile(filePath)
            });

            StatusMessage = "Đã xuất và mở chia sẻ file JSON dữ liệu cá nhân của bạn.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Lỗi khi xuất dữ liệu: {ex.Message}";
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
            _haptic.TriggerClick();

            var res = await _apiClient.RequestAccountDeletionAsync(
                new RequestAccountDeletionRequest(DeletionReason.Trim(), DeletionConfirmPhrase.Trim()));

            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.ErrorMessage ?? "Không thể gửi yêu cầu xóa tài khoản.";
                return;
            }

            DeletionConfirmPhrase = string.Empty;
            ApplyStatus(res.Value);
            StatusMessage = "Đã tiếp nhận yêu cầu xóa tài khoản. Bạn vẫn có thể hủy trong vòng 14 ngày.";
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
            _haptic.TriggerClick();

            var res = await _apiClient.CancelAccountDeletionAsync();
            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.ErrorMessage ?? "Không thể hủy yêu cầu xóa tài khoản.";
                return;
            }

            ApplyStatus(res.Value);
            StatusMessage = "Đã hủy yêu cầu xóa tài khoản. Dữ liệu học tập của bạn tiếp tục được giữ nguyên.";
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
            ? $"Tài khoản dự kiến được ẩn danh vĩnh viễn vào: {status.ScheduledAnonymizationAtUtc.Value.ToLocalTime():HH:mm dd/MM/yyyy}"
            : string.Empty;
    }
}
