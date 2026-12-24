using VinaFlash.Application.Notifications;
namespace VinaFlash.Mobile.Services;

public interface IAppPreferencesService
{
    bool HapticEnabled { get; set; }
    bool SoundEnabled { get; set; }
    bool ReduceMotionEnabled { get; set; }
    bool HighContrastEnabled { get; set; }
    bool? DarkModeOverride { get; set; }
    bool OnboardingCompleted { get; set; }
    bool PendingFirstLessonPrompt { get; set; }
    string LearnReason { get; set; }
    bool DailyReminderEnabled { get; set; }
    string DailyReminderTime { get; set; }
    bool HeartsEnabled { get; set; }

    /// <summary>Tắt thì bài luyện nói chuyển sang gõ tay và không nhận nhiệm vụ nói.</summary>
    bool SpeakingEnabled { get; set; }
}

public sealed class MauiAppPreferencesService : IAppPreferencesService
{
    public bool HapticEnabled
    {
        get => Preferences.Default.Get("vf_haptic_enabled", true);
        set => Preferences.Default.Set("vf_haptic_enabled", value);
    }

    public bool SoundEnabled
    {
        get => Preferences.Default.Get("vf_sound_enabled", true);
        set => Preferences.Default.Set("vf_sound_enabled", value);
    }

    public bool ReduceMotionEnabled
    {
        get => Preferences.Default.Get("vf_reduce_motion_enabled", false);
        set => Preferences.Default.Set("vf_reduce_motion_enabled", value);
    }

    public bool? DarkModeOverride
    {
        get => Preferences.Default.ContainsKey("vf_dark_mode") ? Preferences.Default.Get("vf_dark_mode", false) : null;
        set
        {
            if (value is { } dark) Preferences.Default.Set("vf_dark_mode", dark);
            else Preferences.Default.Remove("vf_dark_mode");
        }
    }

    public bool OnboardingCompleted
    {
        get => Preferences.Default.Get("vf_onboarding_done", false);
        set => Preferences.Default.Set("vf_onboarding_done", value);
    }

    public bool PendingFirstLessonPrompt
    {
        get => Preferences.Default.Get("vf_first_lesson_prompt", false);
        set => Preferences.Default.Set("vf_first_lesson_prompt", value);
    }

    public string LearnReason
    {
        get => Preferences.Default.Get("vf_learn_reason", string.Empty);
        set => Preferences.Default.Set("vf_learn_reason", value);
    }

    public bool HighContrastEnabled
    {
        get => Preferences.Default.Get("vf_high_contrast", false);
        set => Preferences.Default.Set("vf_high_contrast", value);
    }

    public bool DailyReminderEnabled
    {
        get => Preferences.Default.Get("vf_reminder_enabled", false);
        set => Preferences.Default.Set("vf_reminder_enabled", value);
    }

    public string DailyReminderTime
    {
        get => Preferences.Default.Get("vf_reminder_time", "20:00");
        set => Preferences.Default.Set("vf_reminder_time", value);
    }

    /// <summary>
    /// Feature flag hệ thống tim (hearts) - MẶC ĐỊNH TẮT.
    /// </summary>
    public bool HeartsEnabled
    {
        get => Preferences.Default.Get("vf_hearts_enabled", false);
        set => Preferences.Default.Set("vf_hearts_enabled", value);
    }

    public bool SpeakingEnabled
    {
        get => Preferences.Default.Get("vf_speaking_enabled", true);
        set => Preferences.Default.Set("vf_speaking_enabled", value);
    }
}

public interface IDailyReminderService
{
    Task<(bool Granted, string StatusMessage)> ConfigureDailyReminderAsync(bool enabled, string hhMm);
}

/// <summary>
/// Quản lý nhắc học hằng ngày và xin quyền POST_NOTIFICATIONS đúng chuẩn Android 13+ (API 33+).
/// </summary>
public sealed class MauiDailyReminderService : IDailyReminderService
{
    public async Task<(bool Granted, string StatusMessage)> ConfigureDailyReminderAsync(bool enabled, string hhMm)
    {
        if (!NotificationPolicyEngine.TryParseTime(hhMm, out _))
        {
            return (false, "Giờ nhắc phải có dạng HH:mm, ví dụ 20:00.");
        }

        if (!enabled)
        {
            Reminders.SetDaily(false, hhMm);
            return (true, "Đã tắt nhắc học hằng ngày.");
        }

#if ANDROID
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            var status = await Permissions.CheckStatusAsync<AndroidPostNotificationsPermission>();
            if (status != PermissionStatus.Granted)
            {
                status = await Permissions.RequestAsync<AndroidPostNotificationsPermission>();
            }

            if (status != PermissionStatus.Granted)
            {
                return (false, "Bạn chưa cấp quyền thông báo (Android 13+). Hãy bật quyền Thông báo trong Cài đặt ứng dụng.");
            }
        }
#endif

#if ANDROID
        Reminders.SetDaily(true, hhMm);
        return (true, $"Đã hẹn nhắc học lúc {hhMm} mỗi ngày (giờ trên máy).");
#else
        await Task.CompletedTask;
        return (false, "Nhắc học trên máy hiện chỉ có ở bản Android.");
#endif
    }

#if ANDROID
    [System.Runtime.Versioning.SupportedOSPlatform("android33.0")]
    private sealed class AndroidPostNotificationsPermission : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            [(Android.Manifest.Permission.PostNotifications, true)];
    }
#endif
}
