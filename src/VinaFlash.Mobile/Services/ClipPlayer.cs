using VinaFlash.Application.Speaking;

namespace VinaFlash.Mobile.Services;

/// <summary>Phát các tệp Resources/Raw/voice/*.aac do tools/voice/build.py dựng. Một định dạng cho mọi nền tảng.</summary>
public sealed class ClipPlayer : IClipPlayer
{
    public static async Task<VoiceBook> OpenBookAsync()
    {
        await using var json = await FileSystem.OpenAppPackageFileAsync("voice/index.json").ConfigureAwait(false);
        return await VoiceBook.ReadAsync(json).ConfigureAwait(false);
    }

#if ANDROID
    public async Task<bool> PlayAsync(string file, Action started, CancellationToken ct)
    {
        var ended = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var player = new Android.Media.MediaPlayer();
        try
        {
            using (var asset = Android.App.Application.Context.Assets!.OpenFd($"voice/{file}.aac"))
            using (var speech = new Android.Media.AudioAttributes.Builder().SetUsage(Android.Media.AudioUsageKind.Media)!.SetContentType(Android.Media.AudioContentType.Speech)!.Build())
            {
                player.SetAudioAttributes(speech);
                player.SetDataSource(asset.FileDescriptor, asset.StartOffset, asset.Length);
            }

            player.Completion += (_, _) => ended.TrySetResult(true);
            player.Error += (_, e) =>
            {
                e.Handled = true;
                ended.TrySetResult(false);
            };
            player.Prepare(); // tệp nằm sẵn trong máy, vài mili giây
            ct.ThrowIfCancellationRequested();
            player.Start();
            started();
            return await ended.Task.WaitAsync(TimeSpan.FromSeconds(20), ct).ConfigureAwait(false);
        }
        finally
        {
            player.Release(); // dừng tiếng ngay cả khi đang phát dở
            player.Dispose();
        }
    }
#elif WINDOWS
    private readonly Lazy<Platforms.Windows.Speech.WindowsVoice> _speaker = new(() => new Platforms.Windows.Speech.WindowsVoice((int)Platforms.Windows.Speech.ClipReader.Rate));

    public void Prepare() => _ = Task.Run(() => _speaker.Value.Wake());

    public async Task<bool> PlayAsync(string file, Action started, CancellationToken ct)
    {
        var speaker = _speaker.Value;
        speaker.Wake();
        var (samples, rate) = await Platforms.Windows.Speech.ClipReader.ReadAsync(Path.Combine(AppContext.BaseDirectory, "voice", file + ".aac"), ct).ConfigureAwait(false);
        if (samples.Length == 0) return false;
        try
        {
            speaker.Queue(samples, rate, started);
            await speaker.EmptyAsync(ct).ConfigureAwait(false);
            LabSeen.Note("Voice", file);
            return true;
        }
        catch (OperationCanceledException)
        {
            speaker.Silence();
            throw;
        }
    }
#elif VF_APPLE
    public async Task<bool> PlayAsync(string file, Action started, CancellationToken ct)
    {
        if (Foundation.NSBundle.MainBundle.GetUrlForResource(file, "aac", "voice") is not { } url) return false;
        var ended = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        AVFoundation.AVAudioPlayer? player = null;
        Ending? ending = null;
        try
        {
            bool playing = await MainThread.InvokeOnMainThreadAsync(() =>
            {
                Platforms.Apple.AppleAudio.Speak();
                player = AVFoundation.AVAudioPlayer.FromUrl(url, out _);
                if (player is null) return false;
                player.Delegate = ending = new Ending(ended);
                return player.Play();
            }).ConfigureAwait(false);
            if (!playing) return false;
            started();
            return await ended.Task.WaitAsync(TimeSpan.FromSeconds(20), ct).ConfigureAwait(false);
        }
        finally
        {
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (player is not null)
                {
                    player.Delegate = null;
                    player.Stop();
                    player.Dispose();
                }

                ending?.Dispose();
                Platforms.Apple.AppleAudio.Release();
            }).ConfigureAwait(false);
        }
    }

    private sealed class Ending(TaskCompletionSource<bool> ended) : AVFoundation.AVAudioPlayerDelegate
    {
        public override void FinishedPlaying(AVFoundation.AVAudioPlayer player, bool flag) => ended.TrySetResult(true);

        public override void DecoderError(AVFoundation.AVAudioPlayer player, Foundation.NSError? error) => ended.TrySetResult(false);
    }
#else
    public Task<bool> PlayAsync(string file, Action started, CancellationToken ct) => Task.FromResult(false);
#endif
}
