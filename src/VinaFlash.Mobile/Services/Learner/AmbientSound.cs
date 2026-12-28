using VinaFlash.Application.Learner.Ear;

namespace VinaFlash.Mobile.Services.Learner;

/// <summary>Tiếng quán cà phê chạy nền dưới giọng đọc. Tự tạo một lần rồi giữ trong thư mục tạm.</summary>
public sealed class AmbientSound
{
    private const double Volume = 0.45;
    private static readonly SemaphoreSlim Making = new(1, 1);
#if WINDOWS
    private Windows.Media.Playback.MediaPlayer? _player;
#else
    private Plugin.Maui.Audio.IAudioPlayer? _player;
#endif

    public async Task StartAsync()
    {
        Stop();
        try
        {
            string path = await FileAsync();
#if WINDOWS
            _player = new Windows.Media.Playback.MediaPlayer { Volume = Volume, IsLoopingEnabled = true, Source = Windows.Media.Core.MediaSource.CreateFromUri(new Uri(path)) };
            _player.CommandManager.IsEnabled = false;
#else
            _player = Plugin.Maui.Audio.AudioManager.Current.CreatePlayer(new MemoryStream(await File.ReadAllBytesAsync(path)));
            _player.Volume = Volume;
            _player.Loop = true;
#endif
            _player.Play();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message); // không có tiếng nền thì vẫn nghe được câu
        }
    }

    public void Stop()
    {
        var player = _player;
        _player = null;
        if (player is null) return;
#if WINDOWS
        player.Pause();
#else
        player.Stop();
#endif
        player.Dispose();
    }

    private static async Task<string> FileAsync()
    {
        string path = Path.Combine(AppFolders.Cache, "quan-ca-phe-1.wav");
        await Making.WaitAsync();
        try
        {
            if (!File.Exists(path))
            {
                byte[] wave = await Task.Run(() => RealEar.CafeNoise(12, 7));
                await File.WriteAllBytesAsync(path + ".tmp", wave);
                File.Move(path + ".tmp", path, overwrite: true);
            }

            return path;
        }
        finally
        {
            Making.Release();
        }
    }
}
