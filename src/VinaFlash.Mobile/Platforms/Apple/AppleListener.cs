using System.Runtime.InteropServices;
using AVFoundation;
using Foundation;
using Speech;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>Nghe một câu và chuyển thành chữ bằng bộ nhận dạng của hệ thống. Không ghi tiếng ra tệp.</summary>
internal sealed class AppleListener : IDisposable
{
    /// <summary>Đã nghe được chữ rồi mà im chừng này thì coi như nói xong.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1.6);

    // Máy báo nhận dạng tại chỗ được nhưng thiếu gói ngôn ngữ: lần sau nhờ Apple xử lý
    private static bool _needsNetwork;

    private readonly AVAudioEngine _engine = new();
    private readonly SFSpeechAudioBufferRecognitionRequest _request = new() { ShouldReportPartialResults = true };
    private readonly SFSpeechRecognizer? _recognizer;
    private SFSpeechRecognitionTask? _task;
    private Timer? _silence;
    private bool _tapped;

    public AppleListener(string locale) => _recognizer = new SFSpeechRecognizer(NSLocale.FromLocaleIdentifier(locale));

    public static bool IsSupported => new SFSpeechRecognizer(NSLocale.FromLocaleIdentifier("en-US")) is { Available: true };

    /// <summary>Chữ nghe được. Rỗng khi im lặng, null khi không nhận dạng được.</summary>
    /// <param name="level">Độ to từ 0 tới 1 để vẽ sóng âm.</param>
    public async Task<string?> ListenAsync(Action<double>? level, CancellationToken ct)
    {
        if (_recognizer is not { Available: true }) return null;
        var heard = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        string latest = string.Empty;
        bool local = _recognizer.SupportsOnDeviceRecognition && !_needsNetwork;
        _request.RequiresOnDeviceRecognition = local;

        bool started = await MainThread.InvokeOnMainThreadAsync(() =>
        {
            if (!AppleAudio.Listen()) return false;
            var input = _engine.InputNode;
            var format = input.GetBusOutputFormat(0);
            // Không có micro thì định dạng rỗng, gắn vào sẽ làm sập app
            if (format.SampleRate <= 0 || format.ChannelCount == 0) return false;
            input.InstallTapOnBus(0, 1024, format, (buffer, _) =>
            {
                _request.Append(buffer);
                level?.Invoke(Loudness(buffer));
            });
            _tapped = true;
            _engine.Prepare();
            if (!_engine.StartAndReturnError(out _)) return false;
            _silence = new Timer(_ => End(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _task = _recognizer.GetRecognitionTask(_request, (result, error) =>
            {
                if (result is not null)
                {
                    latest = result.BestTranscription.FormattedString;
                    if (result.Final) heard.TrySetResult(latest);
                    else _silence?.Change(Pause, Timeout.InfiniteTimeSpan);
                }

                if (error is null) return;
                if (local && latest.Length == 0) _needsNetwork = true;
                heard.TrySetResult(latest.Length > 0 ? latest : null);
            });
            return true;
        });
        if (!started) return null;

        await using var stop = ct.Register(() =>
        {
            End();
            heard.TrySetResult(latest);
        });
        return await heard.Task;
    }

    /// <summary>Thôi nghe; bộ nhận dạng trả kết quả cuối cùng của phần đã nghe.</summary>
    private void End() => MainThread.BeginInvokeOnMainThread(() =>
    {
        StopMicrophone();
        _request.EndAudio();
    });

    private void StopMicrophone()
    {
        if (!_tapped) return;
        _tapped = false;
        _engine.InputNode.RemoveTapOnBus(0);
        _engine.Stop();
    }

    private static double Loudness(AVAudioPcmBuffer buffer)
    {
        int count = (int)buffer.FrameLength;
        if (count == 0 || buffer.FloatChannelData == IntPtr.Zero) return 0.05;
        var samples = new float[count];
        Marshal.Copy(Marshal.ReadIntPtr(buffer.FloatChannelData), samples, 0, count);
        double sum = 0;
        foreach (float sample in samples) sum += sample * sample;
        // Giọng nói bình thường nằm khoảng -50 tới -10 dB
        double decibels = 20 * Math.Log10(Math.Sqrt(sum / count) + 1e-7);
        return Math.Clamp((decibels + 50) / 40, 0.05, 1);
    }

    public void Dispose()
    {
        _silence?.Dispose();
        MainThread.BeginInvokeOnMainThread(() =>
        {
            StopMicrophone();
            _task?.Cancel();
            _task?.Dispose();
            _request.Dispose();
            _engine.Dispose();
            _recognizer?.Dispose();
            AppleAudio.Release();
        });
    }
}
