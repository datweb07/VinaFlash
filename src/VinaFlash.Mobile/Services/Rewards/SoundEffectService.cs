using System.Collections.Concurrent;
using System.Text;
using Plugin.Maui.Audio;

namespace VinaFlash.Mobile.Services.Rewards;

public enum RewardSoundEffect
{
    XpGain = 0,
    LessonComplete = 1,
    DailyGoal = 2,
    StreakFlame = 3,
    BadgeUnlock = 4,
    GiftOpen = 5,
    ItemFly = 6,
    LeagueUp = 7
}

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

public interface IHapticFeedbackService
{
    void TriggerClick();
    void TriggerCelebration();
}

public sealed class MauiHapticFeedbackService : IHapticFeedbackService
{
    private readonly IAppPreferencesService _preferences;

    public MauiHapticFeedbackService(IAppPreferencesService preferences)
    {
        _preferences = preferences;
    }

    public void TriggerClick() => Perform(HapticFeedbackType.Click);

    public void TriggerCelebration() => Perform(HapticFeedbackType.LongPress);

    private void Perform(HapticFeedbackType type)
    {
        if (!_preferences.HapticEnabled) return;

        try
        {
            if (HapticFeedback.Default.IsSupported)
            {
                HapticFeedback.Default.Perform(type);
            }
        }
        catch
        {
            // Bỏ qua trên thiết bị không hỗ trợ rung (ví dụ Windows desktop)
        }
    }
}

public interface ISoundEffectService
{
    void Play(RewardSoundEffect effect);
}

/// <summary>
/// Phát hiệu ứng âm thanh ngắn (SFX) tự tổng hợp sóng PCM 16-bit trong bộ nhớ qua Plugin.Maui.Audio.
/// Đảm bảo 100% không vi phạm bản quyền asset, dung lượng gần như 0 KB và tôn trọng công tắc SoundEnabled.
/// </summary>
public sealed class MauiSoundEffectService : ISoundEffectService
{
    private readonly IAppPreferencesService _preferences;
    private readonly ConcurrentDictionary<RewardSoundEffect, byte[]> _wavCache = new();

    public MauiSoundEffectService(IAppPreferencesService preferences)
    {
        _preferences = preferences;
    }

    public void Play(RewardSoundEffect effect)
    {
        if (!_preferences.SoundEnabled) return;

        try
        {
            byte[] wavBytes = _wavCache.GetOrAdd(effect, SynthesizeEffect);
            var stream = new MemoryStream(wavBytes, writable: false);
            var player = AudioManager.Current.CreatePlayer(stream);
            player.Volume = 0.55;

            player.PlaybackEnded += (_, _) =>
            {
                try
                {
                    player.Dispose();
                    stream.Dispose();
                }
                catch
                {
                    // Bỏ qua lỗi giải phóng handle nếu player đã đóng
                }
            };

            player.Play();
        }
        catch
        {
            // Không bao giờ để lỗi audio làm gián đoạn trải nghiệm học
        }
    }

    private static byte[] SynthesizeEffect(RewardSoundEffect effect)
    {
        // Mỗi nốt gồm (tần số Hz, độ dài ms, biên độ 0..1)
        (double Freq, int Ms, double Amp)[] notes = effect switch
        {
            RewardSoundEffect.XpGain =>
            [
                (523.25, 70, 0.45),  // C5
                (659.25, 110, 0.50)  // E5
            ],
            RewardSoundEffect.LessonComplete =>
            [
                (523.25, 85, 0.45),  // C5
                (659.25, 85, 0.48),  // E5
                (783.99, 95, 0.52),  // G5
                (1046.50, 220, 0.55) // C6
            ],
            RewardSoundEffect.DailyGoal =>
            [
                (587.33, 90, 0.45),  // D5
                (739.99, 90, 0.48),  // F#5
                (880.00, 180, 0.52)  // A5
            ],
            RewardSoundEffect.StreakFlame =>
            [
                (440.00, 75, 0.42),  // A4
                (587.33, 85, 0.48),  // D5
                (880.00, 190, 0.55)  // A5
            ],
            RewardSoundEffect.BadgeUnlock =>
            [
                (659.25, 80, 0.45),  // E5
                (830.61, 80, 0.48),  // G#5
                (987.77, 90, 0.52),  // B5
                (1318.51, 240, 0.55) // E6
            ],
            RewardSoundEffect.GiftOpen =>
            [
                (392.00, 65, 0.42),  // G4
                (523.25, 75, 0.48),  // C5
                (659.25, 85, 0.50),  // E5
                (783.99, 180, 0.55)  // G5
            ],
            RewardSoundEffect.ItemFly =>
            [
                (880.00, 65, 0.40),  // A5
                (1174.66, 120, 0.46) // D6
            ],
            RewardSoundEffect.LeagueUp =>
            [
                (523.25, 80, 0.45),  // C5
                (659.25, 80, 0.48),  // E5
                (783.99, 80, 0.50),  // G5
                (987.77, 90, 0.52),  // B5
                (1046.50, 260, 0.56) // C6
            ],
            _ => [(659.25, 100, 0.45)]
        };

        return BuildWavPcm16(notes);
    }

    private static byte[] BuildWavPcm16((double Freq, int Ms, double Amp)[] notes)
    {
        const int sampleRate = 22050; // Đủ trong trẻo cho SFX ngắn, giảm 1/2 RAM so với 44.1kHz
        const short channels = 1;
        const short bitsPerSample = 16;

        int totalSamples = notes.Sum(n => (int)(sampleRate * (n.Ms / 1000.0)));
        int dataByteCount = totalSamples * channels * (bitsPerSample / 8);

        using var ms = new MemoryStream(44 + dataByteCount);
        using var writer = new BinaryWriter(ms, System.Text.Encoding.ASCII, leaveOpen: true);

        // RIFF WAV Header
        writer.Write("RIFF"u8);
        writer.Write(36 + dataByteCount);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * (bitsPerSample / 8));
        writer.Write((short)(channels * (bitsPerSample / 8)));
        writer.Write(bitsPerSample);
        writer.Write("data"u8);
        writer.Write(dataByteCount);

        foreach (var (freq, durationMs, amp) in notes)
        {
            int count = (int)(sampleRate * (durationMs / 1000.0));
            int attackSamples = Math.Max(1, (int)(sampleRate * 0.008));
            int releaseSamples = Math.Max(1, (int)(sampleRate * 0.035));

            for (int i = 0; i < count; i++)
            {
                double t = (double)i / sampleRate;
                // Hòa âm nhẹ (cơ bản + bậc 2 nhỏ) tạo cảm giác marimba ấm thay vì tiếng bíp thô
                double wave = Math.Sin(2.0 * Math.PI * freq * t) * 0.82
                            + Math.Sin(4.0 * Math.PI * freq * t) * 0.18;

                double env = 1.0;
                if (i < attackSamples)
                {
                    env = (double)i / attackSamples;
                }
                else if (i > count - releaseSamples)
                {
                    env = Math.Max(0.0, (double)(count - i) / releaseSamples);
                }

                short sample = (short)Math.Clamp(wave * env * amp * short.MaxValue, short.MinValue, short.MaxValue);
                writer.Write(sample);
            }
        }

        writer.Flush();
        return ms.ToArray();
    }
}
