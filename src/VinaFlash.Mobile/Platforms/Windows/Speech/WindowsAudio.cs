using System.Runtime.InteropServices;

namespace VinaFlash.Mobile.Platforms.Windows.Speech;

/// <summary>
/// Thu và phát lại giọng trên Windows, cùng tên và cùng cách gọi với Plugin.Maui.Audio mà Android và Apple dùng,
/// vì thư viện đó không nạp được trên Windows.
/// </summary>
internal sealed class AudioManager
{
    public static AudioManager Current { get; } = new();

    public WindowsRecorder CreateRecorder() => new();

    public WindowsClip CreatePlayer(Stream sound) => new(sound);
}

internal sealed class WindowsRecorder
{
    /// <summary>Quên bấm dừng thì micro cũng không mở mãi.</summary>
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(60);

    private Microphone? _mic;
    private Task? _writing;

    public bool IsRecording => _writing is { IsCompleted: false };

    /// <summary>Trả về khi micro đã mở thật; không mở được thì ném <see cref="MicException"/>.</summary>
    public async Task StartAsync(string path)
    {
        var mic = _mic = await Task.Run(Microphone.Open);
        _writing = Task.Run(() => Write(mic, path));
    }

    public async Task StopAsync()
    {
        _mic?.Dispose();
        if (_writing is not null) await _writing;
    }

    private static void Write(Microphone mic, string path)
    {
        using (mic)
        using (var file = File.Create(path))
        using (var wav = new BinaryWriter(file))
        {
            Header(0);
            var frame = new short[Microphone.FrameSamples];
            int bytes = 0;
            try
            {
                while (bytes < Longest.TotalSeconds * Microphone.Rate * 2 && mic.Read(frame))
                {
                    wav.Write(MemoryMarshal.AsBytes(frame.AsSpan()));
                    bytes += frame.Length * 2;
                }
            }
            catch (MicException)
            {
                // Rút micro giữa chừng: giữ phần đã thu
            }

            file.Position = 0;
            Header(bytes);

            void Header(int length)
            {
                wav.Write("RIFF"u8);
                wav.Write(36 + length);
                wav.Write("WAVEfmt "u8);
                wav.Write(16);
                wav.Write((short)1);
                wav.Write((short)1);
                wav.Write(Microphone.Rate);
                wav.Write(Microphone.Rate * 2);
                wav.Write((short)2);
                wav.Write((short)16);
                wav.Write("data"u8);
                wav.Write(length);
            }
        }
    }
}

internal sealed class WindowsClip : IDisposable
{
    private readonly global::Windows.Media.Playback.MediaPlayer _player = new();
    private readonly Application.Effects.SoundGate _gate = IPlatformApplication.Current!.Services.GetRequiredService<Application.Effects.SoundGate>();

    public event EventHandler? PlaybackEnded;

    public WindowsClip(Stream sound)
    {
        _player.CommandManager.IsEnabled = false;
        _player.MediaEnded += (_, _) => PlaybackEnded?.Invoke(this, EventArgs.Empty);
        _player.Source = global::Windows.Media.Core.MediaSource.CreateFromStream(sound.AsRandomAccessStream(), "audio/wav");
        _gate.ListeningStarted += Stop;
    }

    public void Play() => _player.Play();

    public void Stop() => _player.Pause();

    public void Dispose()
    {
        _gate.ListeningStarted -= Stop;
        _player.Dispose();
    }
}
