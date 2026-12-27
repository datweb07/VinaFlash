namespace VinaFlash.Mobile.Services.Rewards;

/// <summary>Kiểu rung theo ý nghĩa, không theo độ mạnh.</summary>
public enum HapticEffect
{
    /// <summary>Nhấn một nút.</summary>
    Tap,
    /// <summary>Chọn, nhặt hoặc thả một mục.</summary>
    Select,
    Success,
    Warning,
    Error,
    /// <summary>Đạt mốc lớn.</summary>
    Milestone,
    /// <summary>Đúng lúc nắp rương bật ra.</summary>
    ChestOpen
}

public interface IHapticFeedbackService
{
    void Play(HapticEffect effect);
}

public sealed class MauiHapticFeedbackService(IAppPreferencesService preferences) : IHapticFeedbackService
{
    public void Play(HapticEffect effect)
    {
        if (!preferences.HapticEnabled || !ThisDevice.CanVibrate) return;

        try
        {
#if ANDROID
            if (OperatingSystem.IsAndroidVersionAtLeast(29) && Vibrate(effect)) return;
#elif IOS
            MainThread.BeginInvokeOnMainThread(() => Tap(effect));
            return;
#endif
#if !IOS
            if (HapticFeedback.Default.IsSupported)
            {
                HapticFeedback.Default.Perform(effect is HapticEffect.Tap or HapticEffect.Select or HapticEffect.Success
                    ? HapticFeedbackType.Click
                    : HapticFeedbackType.LongPress);
            }
#endif
        }
        catch (Exception ex)
        {
            // Máy không có bộ rung (Windows, máy tính bảng): học vẫn bình thường
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

#if IOS
    private static void Tap(HapticEffect effect)
    {
        switch (effect)
        {
            case HapticEffect.Select:
                using (var select = new UIKit.UISelectionFeedbackGenerator()) select.SelectionChanged();
                break;
            case HapticEffect.Success or HapticEffect.Warning or HapticEffect.Error or HapticEffect.Milestone:
                using (var note = new UIKit.UINotificationFeedbackGenerator())
                {
                    note.NotificationOccurred(effect switch
                    {
                        HapticEffect.Warning => UIKit.UINotificationFeedbackType.Warning,
                        HapticEffect.Error => UIKit.UINotificationFeedbackType.Error,
                        _ => UIKit.UINotificationFeedbackType.Success
                    });
                }

                break;
            default:
#pragma warning disable CA1422 // cách mới (17.5) đòi gắn vào một view, cách này vẫn chạy
                using (var impact = new UIKit.UIImpactFeedbackGenerator(effect == HapticEffect.ChestOpen ? UIKit.UIImpactFeedbackStyle.Heavy : UIKit.UIImpactFeedbackStyle.Light)) impact.ImpactOccurred();
#pragma warning restore CA1422
                break;
        }
    }
#endif

#if ANDROID
    private Android.OS.Vibrator? _vibrator;

    [System.Runtime.Versioning.SupportedOSPlatform("android29.0")]
    private bool Vibrate(HapticEffect effect)
    {
        _vibrator ??= FindVibrator();
        if (_vibrator is not { HasVibrator: true } vibrator) return false;

        var vibration = Compose(vibrator, effect) ?? Android.OS.VibrationEffect.CreatePredefined(effect switch
        {
            HapticEffect.Tap => Android.OS.VibrationEffect.EffectTick,
            HapticEffect.Select or HapticEffect.Success => Android.OS.VibrationEffect.EffectClick,
            HapticEffect.Warning or HapticEffect.Error => Android.OS.VibrationEffect.EffectDoubleClick,
            _ => Android.OS.VibrationEffect.EffectHeavyClick
        });
        vibrator.Vibrate(vibration);
        return true;
    }

    private static Android.OS.Vibrator? FindVibrator()
    {
        var context = Android.App.Application.Context;
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            return ((Android.OS.VibratorManager?)context.GetSystemService(Android.Content.Context.VibratorManagerService))?.DefaultVibrator;
        }

#pragma warning disable CA1422 // Android 10 và 11 chỉ có cách này
        return (Android.OS.Vibrator?)context.GetSystemService(Android.Content.Context.VibratorService);
#pragma warning restore CA1422
    }

    /// <summary>Ghép nhiều nhịp, chỉ khi máy báo làm được mọi nhịp cần dùng.</summary>
    private static Android.OS.VibrationEffect? Compose(Android.OS.Vibrator vibrator, HapticEffect effect)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(30)) return null;
        const int click = (int)Android.OS.VibrationEffectCompositionPrimitive.Click;
        const int tick = (int)Android.OS.VibrationEffectCompositionPrimitive.Tick;
        (int Primitive, float Scale, int Delay)[] beats = effect switch
        {
            HapticEffect.Success => [(tick, 0.6f, 0), (click, 0.8f, 60)],
            HapticEffect.Milestone => [(tick, 0.4f, 0), (tick, 0.7f, 70), (click, 1f, 70)],
            HapticEffect.ChestOpen => [(click, 1f, 0), (tick, 0.7f, 60), (tick, 0.4f, 70)],
            _ => []
        };
        if (beats.Length == 0 || !vibrator.AreAllPrimitivesSupported(click, tick)) return null;

        var composition = Android.OS.VibrationEffect.StartComposition();
        foreach (var (primitive, scale, delay) in beats) composition.AddPrimitive(primitive, scale, delay);
        return composition.Compose();
    }
#endif
}
