using System.Diagnostics;
using VinaFlash.Application.Effects;

namespace VinaFlash.Mobile.Services.Rewards;

public interface ISoundEffectService
{
    void Play(SoundEffect effect);

    /// <summary>Nạp sẵn mọi tiếng để lúc cần là kêu ngay.</summary>
    void Preload();

    /// <summary>Máy đang để im lặng hoặc rung nên hiệu ứng không kêu.</summary>
    bool IsDeviceSilent { get; }
}

/// <summary>
/// Phát các file trong Resources/Raw/sfx. Không xin quyền phát của hệ thống nên nhạc người dùng đang nghe không bị dừng;
/// im lặng khi máy để im lặng hoặc rung, khi đang đọc mẫu, thu âm, hoặc app ở nền.
/// </summary>
public sealed class MauiSoundEffectService : ISoundEffectService
{
    private readonly IAppPreferencesService _preferences;

    public bool IsDeviceSilent => _player.IsSilentMode;
    private readonly SoundGate _gate;
    private readonly SoundMixer _mixer = new();
    private readonly SoundShuffle _shuffle = new(Random.Shared);
    private readonly ISoundPlayer _player = new SoundPlayer();
    private readonly object _sync = new();
    private bool _loaded;

    public MauiSoundEffectService(IAppPreferencesService preferences, SoundGate gate)
    {
        _preferences = preferences;
        _gate = gate;
        gate.Muted += StopAll;
    }

    public void Preload()
    {
        lock (_sync)
        {
            if (_loaded) return;
            _loaded = true;
        }

        _ = Task.Run(() => Safe(() =>
        {
            foreach (var effect in Enum.GetValues<SoundEffect>()) LoadAll(effect);

            void LoadAll(SoundEffect effect)
            {
                foreach (string file in SoundCatalog.Get(effect).Files) _player.Load(file);
            }
        }));
    }

    public void Play(SoundEffect effect)
    {
        if (!_preferences.SoundEnabled || _gate.IsMuted || _player.IsSilentMode) return;
        Preload();

        Safe(() =>
        {
            lock (_sync)
            {
                if (_mixer.Admit(effect, Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency) is not { } mix) return;
                if (mix.StopVoice is { } stop) _player.Stop(stop);
                foreach (var (voice, volume) in mix.Volumes)
                {
                    if (voice != mix.Voice) _player.SetVolume(voice, volume);
                }

                _player.Play(mix.Voice, _shuffle.Next(effect), mix.Volumes[mix.Voice]);
            }
        });
    }

    private void StopAll() => Safe(() =>
    {
        lock (_sync)
        {
            _mixer.Clear();
            _player.StopAll();
        }
    });

    private static void Safe(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            // Lỗi âm thanh không bao giờ được làm gián đoạn việc học
            Debug.WriteLine(ex.Message);
        }
    }
}

/// <summary>Phần phát tiếng riêng của từng nền tảng. "Voice" là số do <see cref="SoundMixer"/> cấp.</summary>
internal interface ISoundPlayer
{
    bool IsSilentMode { get; }
    void Load(string file);
    void Play(int voice, string file, double volume);
    void SetVolume(int voice, double volume);
    void Stop(int voice);
    void StopAll();
}

#if ANDROID
internal sealed class SoundPlayer : ISoundPlayer
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> _sounds = new();
    private readonly Dictionary<int, int> _streams = [];
    private readonly Android.Media.SoundPool _pool = new Android.Media.SoundPool.Builder()
        .SetMaxStreams(3)!
        .SetAudioAttributes(new Android.Media.AudioAttributes.Builder()
            .SetUsage(Android.Media.AudioUsageKind.Game)!
            .SetContentType(Android.Media.AudioContentType.Sonification)!
            .Build())!
        .Build()!;

    public bool IsSilentMode =>
        Android.App.Application.Context.GetSystemService(Android.Content.Context.AudioService) is Android.Media.AudioManager
        {
            RingerMode: not Android.Media.RingerMode.Normal
        };

    public void Load(string file)
    {
        if (_sounds.ContainsKey(file)) return;
        using var asset = Android.App.Application.Context.Assets!.OpenFd($"sfx/{file}.ogg");
        _sounds[file] = _pool.Load(asset, 1);
    }

    public void Play(int voice, string file, double volume)
    {
        // Chưa nạp xong thì bỏ qua: một tiếng kêu muộn còn khó chịu hơn không kêu
        if (!_sounds.TryGetValue(file, out int sound)) return;
        int stream = _pool.Play(sound, (float)volume, (float)volume, 1, 0, 1f);
        if (stream == 0) return;
        if (_streams.Count > 16) _streams.Remove(_streams.Keys.Min());
        _streams[voice] = stream;
    }

    public void SetVolume(int voice, double volume)
    {
        if (_streams.TryGetValue(voice, out int stream)) _pool.SetVolume(stream, (float)volume, (float)volume);
    }

    public void Stop(int voice)
    {
        if (_streams.Remove(voice, out int stream)) _pool.Stop(stream);
    }

    public void StopAll()
    {
        foreach (int stream in _streams.Values) _pool.Stop(stream);
        _streams.Clear();
    }
}
#elif WINDOWS
/// <summary>
/// Dùng trình phát của Windows: Plugin.Maui.Audio 5.0 đòi WinRT.Runtime mới hơn bản đi kèm nên làm app sập ngay lúc mở.
/// </summary>
internal sealed class SoundPlayer : ISoundPlayer
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> _sounds = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, Windows.Media.Playback.MediaPlayer> _players = new();

    public bool IsSilentMode => false;

    public void Load(string file)
    {
        if (_sounds.ContainsKey(file)) return;
        using var source = FileSystem.OpenAppPackageFileAsync($"sfx/{file}.ogg").GetAwaiter().GetResult();
        using var copy = new MemoryStream();
        source.CopyTo(copy);
        _sounds[file] = copy.ToArray();
    }

    public void Play(int voice, string file, double volume)
    {
        if (!_sounds.TryGetValue(file, out var data)) return;
        var player = new Windows.Media.Playback.MediaPlayer { Volume = volume };
        player.CommandManager.IsEnabled = false;
        player.MediaEnded += (_, _) => Stop(voice);
        player.Source = Windows.Media.Core.MediaSource.CreateFromStream(new MemoryStream(data, writable: false).AsRandomAccessStream(), "audio/ogg");
        _players[voice] = player;
        player.Play();
    }

    public void SetVolume(int voice, double volume)
    {
        if (_players.TryGetValue(voice, out var player)) player.Volume = volume;
    }

    public void Stop(int voice)
    {
        if (_players.TryRemove(voice, out var player)) player.Dispose();
    }

    public void StopAll()
    {
        foreach (int voice in _players.Keys) Stop(voice);
    }
}
#else
internal sealed class SoundPlayer : ISoundPlayer
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> _sounds = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, Plugin.Maui.Audio.IAudioPlayer> _players = new();

    public bool IsSilentMode => false;

    public void Load(string file)
    {
        if (_sounds.ContainsKey(file)) return;
        using var source = FileSystem.OpenAppPackageFileAsync($"sfx/{file}.ogg").GetAwaiter().GetResult();
        using var copy = new MemoryStream();
        source.CopyTo(copy);
        _sounds[file] = copy.ToArray();
    }

    public void Play(int voice, string file, double volume)
    {
        if (!_sounds.TryGetValue(file, out var data)) return;
        var player = Plugin.Maui.Audio.AudioManager.Current.CreatePlayer(new MemoryStream(data, writable: false));
        player.Volume = volume;
        player.PlaybackEnded += (_, _) => Stop(voice);
        _players[voice] = player;
        player.Play();
    }

    public void SetVolume(int voice, double volume)
    {
        if (_players.TryGetValue(voice, out var player)) player.Volume = volume;
    }

    public void Stop(int voice)
    {
        if (_players.TryRemove(voice, out var player)) player.Dispose();
    }

    public void StopAll()
    {
        foreach (int voice in _players.Keys) Stop(voice);
    }
}
#endif
