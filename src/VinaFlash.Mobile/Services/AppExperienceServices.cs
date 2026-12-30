using VinaFlash.Mobile.Resources.Strings;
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

    /// <summary>Câu nào có sẵn tệp thì nghe giọng tự nhiên. Tắt thì mọi câu dùng giọng của máy.</summary>
    bool NaturalVoice { get; set; }

    /// <summary>Tắt thì sau bài học không hiện màn của sự kiện theo mùa; phần thưởng vẫn nhận đủ.</summary>
    bool ShowEventResults { get; set; }

    /// <summary>Ngày dùng khiên gần nhất đã được báo cho người học.</summary>
    DateOnly? LastFreezeShown { get; set; }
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

    public bool NaturalVoice
    {
        get => Preferences.Default.Get("vf_natural_voice", true);
        set => Preferences.Default.Set("vf_natural_voice", value);
    }

    public bool ShowEventResults
    {
        get => Preferences.Default.Get("vf_event_results", true);
        set => Preferences.Default.Set("vf_event_results", value);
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

    public DateOnly? LastFreezeShown
    {
        get => DateOnly.TryParseExact(Preferences.Default.Get("vf_last_freeze_shown", string.Empty), "yyyy-MM-dd", out var day) ? day : null;
        set => Preferences.Default.Set("vf_last_freeze_shown", value?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty);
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
/// Quản lý nhắc học hằng ngày và xin quyền thông báo (Android 13+, iPhone, Mac).
/// </summary>
public sealed class MauiDailyReminderService : IDailyReminderService
{
    public async Task<(bool Granted, string StatusMessage)> ConfigureDailyReminderAsync(bool enabled, string hhMm)
    {
        if (!NotificationPolicyEngine.TryParseTime(hhMm, out _))
        {
            return (false, AppStrings.GioNhacPhaiCoDangHh);
        }

        if (!enabled)
        {
            Reminders.SetDaily(false, hhMm);
            return (true, AppStrings.DaTatNhacHocHangNgay);
        }

        if (!await NotificationPermission.AskAsync()) return (false, AppStrings.BanChuaCapQuyenThongBao);

#if ANDROID || VF_APPLE
        Reminders.SetDaily(true, hhMm);
        return (true, string.Format(AppStrings.DaHenNhacHocLucMoiFormat, hhMm));
#else
        await Task.CompletedTask;
        return (false, AppStrings.NhacHocTrenMayHienChi);
#endif
    }
}

/// <summary>Xin quyền hiện thông báo. Máy không cần xin thì coi như đã có.</summary>
public static class NotificationPermission
{
    public static async Task<bool> AskAsync()
    {
#if ANDROID
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            var status = await Permissions.CheckStatusAsync<AndroidPostNotificationsPermission>();
            if (status != PermissionStatus.Granted) status = await Permissions.RequestAsync<AndroidPostNotificationsPermission>();
            return status == PermissionStatus.Granted;
        }

        return true;
#elif VF_APPLE
        return await Platforms.Apple.AppleReminders.AskAsync();
#else
        await Task.CompletedTask;
        return true;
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
