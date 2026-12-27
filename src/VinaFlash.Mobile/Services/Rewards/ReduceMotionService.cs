namespace VinaFlash.Mobile.Services.Rewards;

public interface IReduceMotionService
{
    bool IsReduceMotionEnabled { get; }
}

public sealed class MauiReduceMotionService : IReduceMotionService
{
    private readonly IAppPreferencesService _preferences;

    public MauiReduceMotionService(IAppPreferencesService preferences)
    {
        _preferences = preferences;
    }

    public bool IsReduceMotionEnabled
    {
        get
        {
            if (_preferences.ReduceMotionEnabled)
            {
                return true;
            }

            try
            {
#if ANDROID
                var context = Android.App.Application.Context;
                if (context?.ContentResolver is not null)
                {
                    float scale = Android.Provider.Settings.Global.GetFloat(
                        context.ContentResolver,
                        Android.Provider.Settings.Global.AnimatorDurationScale,
                        1.0f);
                    return scale <= 0.01f;
                }
#elif WINDOWS
                var uiSettings = new Windows.UI.ViewManagement.UISettings();
                return !uiSettings.AnimationsEnabled;
#elif VF_APPLE
                return UIKit.UIAccessibility.IsReduceMotionEnabled;
#endif
            }
            catch
            {
                // Fallback an toàn nếu nền tảng không cho đọc cờ hệ thống
            }

            return false;
        }
    }
}
