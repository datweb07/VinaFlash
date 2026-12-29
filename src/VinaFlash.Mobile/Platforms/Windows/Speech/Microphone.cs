using System.Runtime.InteropServices;
using static VinaFlash.Mobile.Platforms.Windows.Wasapi;

namespace VinaFlash.Mobile.Platforms.Windows.Speech;

internal enum MicProblem
{
    /// <summary>Máy không có micro nào.</summary>
    Missing,
    /// <summary>Quyền micro đang tắt.</summary>
    Denied,
    /// <summary>App khác giữ riêng micro.</summary>
    Busy,
    /// <summary>Đang thu thì micro bị rút.</summary>
    Lost
}

internal sealed class MicException(MicProblem problem, string detail) : Exception(detail)
{
    public MicProblem Problem => problem;
}

/// <summary>
/// Micro mặc định của Windows, thu 16 kHz, một kênh, 16 bit. Dùng thẳng WASAPI có sẵn trong Windows nên không kéo thêm thư viện.
/// Mỗi lúc chỉ một nơi được giữ: nơi mở sau thì nơi mở trước bị đóng.
/// </summary>
internal sealed class Microphone : IDisposable
{
    public const int Rate = 16000, FrameSamples = 480;
    public static readonly TimeSpan FrameLength = TimeSpan.FromMilliseconds(30);

    private static readonly object Turn = new();
    private static Microphone? _current;

    private readonly CancellationTokenSource _closing = new();
    private readonly object _sync = new();
    private readonly Queue<short> _ready = new();
    private IAudioClient? _client;
    private IAudioCaptureClient? _capture;

    /// <summary>Bị đóng vì nơi khác cần micro, app thu nhỏ hoặc máy sắp ngủ.</summary>
    public CancellationToken Closed { get; }

    private Microphone() => Closed = _closing.Token;

    public static bool IsOpen
    {
        get { lock (Turn) return _current is not null; }
    }

    /// <summary>Gọi ở luồng phụ: lần đầu Windows có thể mất vài trăm mili giây. Hỏng thì ném <see cref="MicException"/>.</summary>
    public static Microphone Open()
    {
        var mic = new Microphone();
        lock (Turn)
        {
            _current?.Dispose();
            _current = mic;
        }

        try
        {
            mic.Start();
            return mic;
        }
        catch
        {
            mic.Dispose();
            throw;
        }
    }

    public static void CloseAny()
    {
        lock (Turn) _current?.Dispose();
    }

    /// <summary>Thu nhỏ app hoặc máy sắp ngủ thì micro đóng ngay, không đợi hết lượt nghe.</summary>
    public static void CloseWhenAway(Application.Effects.SoundGate gate)
    {
        gate.WentToBackground += CloseAny;
        try
        {
            Microsoft.Windows.System.Power.PowerManager.SystemSuspendStatusChanged += (_, _) => CloseAny();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message); // Windows không báo được thì vẫn còn giới hạn thời gian của lượt nghe
        }
    }

    private void Start()
    {
        string? id = null;
#if VF_DEV || VF_LAB
        // Chỉ bản thử: VF_MIC là mã một nguồn vào khác, kể cả mã không tồn tại
        id = Environment.GetEnvironmentVariable("VF_MIC");
        if (id == "denied") throw new MicException(MicProblem.Denied, "VF_MIC");
        if (id == "busy") throw new MicException(MicProblem.Busy, "VF_MIC");
        if (id is "lost" or "") id = null;
#endif
        lock (_sync)
        {
            var devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            Check(id is null ? devices.GetDefaultAudioEndpoint(Capture, 0, out var device) : devices.GetDevice(id, out device), missing: true);
            var kind = typeof(IAudioClient).GUID;
            Check(device.Activate(ref kind, 23, 0, out object client));
            _client = (IAudioClient)client;
            var format = WaveFormat.Mono(Rate);
            // Windows tự đổi sang 16 kHz một kênh; đệm nửa giây để máy bận một chút cũng không mất tiếng
            Check(_client.Initialize(0, AutoConvert, 5_000_000, 0, ref format, 0));
            var service = typeof(IAudioCaptureClient).GUID;
            Check(_client.GetService(ref service, out object capture));
            _capture = (IAudioCaptureClient)capture;
            Check(_client.Start());
        }
    }

    /// <summary>Chờ đủ một khung 30 ms. Trả về false khi micro đã đóng.</summary>
    public bool Read(short[] frame)
    {
        while (!_closing.IsCancellationRequested)
        {
            lock (_sync)
            {
                if (_capture is null) return false;
                Drain();
                if (_ready.Count >= frame.Length)
                {
                    for (int i = 0; i < frame.Length; i++) frame[i] = _ready.Dequeue();
                    return true;
                }
            }

            Thread.Sleep(8);
        }

        return false;
    }

    private void Drain()
    {
        while (true)
        {
            Check(_capture!.GetNextPacketSize(out int waiting));
            if (waiting == 0) return;
            Check(_capture.GetBuffer(out nint data, out int count, out int flags, out _, out _));
            // Cờ 2: Windows báo đoạn này im lặng và không bảo đảm có gì trong bộ đệm
            var samples = new short[count];
            if ((flags & 2) == 0) Marshal.Copy(data, samples, 0, count);
            foreach (short s in samples) _ready.Enqueue(s);
            Check(_capture.ReleaseBuffer(count));
        }
    }

    public void Dispose()
    {
        lock (Turn)
        {
            if (_current == this) _current = null;
        }

        _closing.Cancel();
        lock (_sync)
        {
            if (_client is null) return;
            _client.Stop();
            // Nhả ngay chứ không đợi dọn bộ nhớ: biểu tượng micro trên thanh tác vụ phải tắt theo
            if (_capture is not null) Marshal.FinalReleaseComObject(_capture);
            Marshal.FinalReleaseComObject(_client);
            (_capture, _client) = (null, null);
        }
    }

    private static void Check(int result, bool missing = false)
    {
        if (result >= 0) return;
        throw new MicException(result switch
        {
            unchecked((int)0x80070005) => MicProblem.Denied,
            unchecked((int)0x8889000A) => MicProblem.Busy,
            unchecked((int)0x88890004) => MicProblem.Lost,
            _ when missing => MicProblem.Missing,
            _ => MicProblem.Busy
        }, $"0x{result:X8}");
    }
}
