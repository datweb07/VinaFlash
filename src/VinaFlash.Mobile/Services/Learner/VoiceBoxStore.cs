using System.Globalization;
using Plugin.Maui.Audio;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Voice;
using VinaFlash.Application.Services;

namespace VinaFlash.Mobile.Services.Learner;

/// <summary>
/// Hộp giọng nói. Tệp chỉ nằm trong thư mục riêng của app trên máy này: không đồng bộ, không tải lên,
/// và bị loại khỏi bản sao lưu tự động của Android (Resources/xml/backup_rules.xml, extraction_rules.xml).
/// </summary>
public sealed class VoiceBoxStore(ILearnerStore store, SoundGate gate, IDateTimeProvider clock, IXpStreakCalculator days)
{
    private const string Prefix = LearnerKinds.VoicePrefix, NoKey = "vf_voice_declined";
    private IAudioRecorder? _recorder;
    private IAudioPlayer? _player;
    private IDisposable? _quiet;

    /// <summary>Trên Windows thư viện thu âm không nạp được nên phần này ẩn hẳn.</summary>
    public static bool Works => OperatingSystem.IsAndroid() || ThisDevice.IsApple;

    /// <summary>Người học đã nói không: không hỏi lại nữa.</summary>
    public static bool Declined
    {
        get => Preferences.Default.Get(NoKey, false);
        set => Preferences.Default.Set(NoKey, value);
    }

    public DateOnly Today => days.ResolveLocalDate(clock.UtcNow, "Asia/Ho_Chi_Minh");

    private static string Folder => Directory.CreateDirectory(Path.Combine(AppFolders.Data, "voice")).FullName;

    public static string PathOf(VoiceClip clip) => Path.Combine(Folder, clip.File);

    public async Task<IReadOnlyList<VoiceClip>> ListAsync() =>
        (await store.ListAsync<VoiceClip>(LearnerKinds.Device)).Where(e => e.Key.StartsWith(Prefix, StringComparison.Ordinal) && File.Exists(PathOf(e.Value))).Select(e => e.Value).OrderBy(c => c.Slot).ToList();

    public async Task<bool> StartAsync(string file)
    {
        try
        {
            if (await Permissions.RequestAsync<Permissions.Microphone>() != PermissionStatus.Granted) return false;
            StopPlaying();
            _quiet = gate.Hold();
            _recorder = AudioManager.Current.CreateRecorder();
            await _recorder.StartAsync(Path.Combine(Folder, file));
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            _quiet?.Dispose();
            return false;
        }
    }

    public async Task StopAsync()
    {
        try
        {
            if (_recorder?.IsRecording == true) await _recorder.StopAsync();
        }
        finally
        {
            _recorder = null;
            _quiet?.Dispose();
            _quiet = null;
        }
    }

    public Task KeepAsync(int slot, string file) =>
        store.SaveAsync(LearnerKinds.Device, Prefix + slot, new VoiceClip(slot, Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), file));

    public static void Discard(string file)
    {
        string path = Path.Combine(Folder, file);
        if (File.Exists(path)) File.Delete(path);
    }

    public async Task RemoveAsync(VoiceClip clip)
    {
        StopPlaying();
        Discard(clip.File);
        await store.RemoveAsync(LearnerKinds.Device, Prefix + clip.Slot);
    }

    public void Play(string file)
    {
        StopPlaying();
        _player = AudioManager.Current.CreatePlayer(new MemoryStream(File.ReadAllBytes(Path.Combine(Folder, file))));
        _player.Play();
    }

    public void StopPlaying()
    {
        _player?.Stop();
        _player?.Dispose();
        _player = null;
    }

    public Task CountAsync(bool finished) => store.CountAsync(LearnerFeatures.VoiceBox, finished);
}
