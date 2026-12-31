using System.Runtime.InteropServices;
using VinaFlash.Application.Effects;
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

    private const int Stuck = 4000;

#if VF_DEV || VF_LAB
    private bool _loop;
#endif
    private readonly CancellationTokenSource _closing = new();
    private readonly object _sync = new();
    private readonly Queue<short> _ready = new();
    private int _turnOfDevice;
    private bool _followsDefault;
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
        int extra = 0;
#if VF_DEV || VF_LAB
        // Chỉ bản thử: VF_MIC là mã một nguồn vào khác, kể cả mã không tồn tại
        id = Environment.GetEnvironmentVariable("VF_MIC");
        if (id == "denied") throw new MicException(MicProblem.Denied, "VF_MIC");
        if (id == "busy") throw new MicException(MicProblem.Busy, "VF_MIC");
        // Thu thẳng, bỏ qua bộ khử vọng của máy: để laptop nghe được câu thử do chính loa của nó đọc
        bool raw = id == "raw";
        // Nghe thẳng tiếng đang ra loa, không qua không khí: đo được cả đường đi khi phòng ồn
        bool loop = id == "loop";
        _loop = loop;
        if (loop) extra = 0x20000;
        if (id is "lost" or "raw" or "loop" or "") id = null;
#endif
        lock (_sync)
        {
            _turnOfDevice = DefaultDevices.Mic.Turn;
            _followsDefault = id is null && extra == 0;
            var devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            var device = default(IMMDevice);
#if VF_DEV || VF_LAB
            if (loop) Check(devices.GetDefaultAudioEndpoint(Render, 0, out device), missing: true);
#endif
            if (device is null) Check(id is null ? devices.GetDefaultAudioEndpoint(Capture, 0, out device) : devices.GetDevice(id, out device), missing: true);
            var kind = typeof(IAudioClient).GUID;
            Check(device.Activate(ref kind, 23, 0, out object client));
            _client = (IAudioClient)client;
#if VF_DEV || VF_LAB
            if (raw && client is IAudioClient2 direct)
            {
                var wanted = new ClientProperties { Size = Marshal.SizeOf<ClientProperties>(), Options = 1 };
                Check(direct.SetClientProperties(ref wanted));
            }
#endif
            var format = WaveFormat.Mono(Rate);
            // Windows tự đổi sang 16 kHz một kênh; đệm nửa giây để máy bận một chút cũng không mất tiếng
            Check(_client.Initialize(0, AutoConvert | extra, 5_000_000, 0, ref format, 0));
            var service = typeof(IAudioCaptureClient).GUID;
            Check(_client.GetService(ref service, out object capture));
            _capture = (IAudioCaptureClient)capture;
            Check(_client.Start());
        }
    }

    /// <summary>Chờ đủ một khung 30 ms. Trả về false khi micro đã đóng.</summary>
    public bool Read(short[] frame)
    {
        long asked = Environment.TickCount64;
        while (!_closing.IsCancellationRequested)
        {
            lock (_sync)
            {
                if (_capture is null) return false;
                try
                {
                    // Vừa cắm tai nghe có micro: nghe tiếp bằng cái mới, phần đã thu vẫn giữ
                    if (_followsDefault && DefaultDevices.Mic.Turn != _turnOfDevice) throw new MicException(MicProblem.Lost, "default changed");
                    Drain();
                }
                catch (MicException ex) when (_followsDefault && ex.Problem == MicProblem.Lost)
                {
                    Reopen();
                    asked = Environment.TickCount64;
                    continue;
                }

                if (_ready.Count >= frame.Length)
                {
                    for (int i = 0; i < frame.Length; i++) frame[i] = _ready.Dequeue();
                    return true;
                }
            }

#if VF_DEV || VF_LAB
            // Loa đang im thì không có gì để thu thẳng: coi là một khung im lặng
            if (_loop && Environment.TickCount64 - asked > 45)
            {
                Array.Clear(frame);
                return true;
            }
#endif
            // Micro thật lúc nào cũng đưa tiếng, kể cả tiếng im. Ngừng hẳn là thiết bị đã treo: đóng, đừng để mở mãi
            if (Environment.TickCount64 - asked > Stuck) throw new MicException(MicProblem.Lost, "no data");
            Thread.Sleep(8);
        }

        return false;
    }

    /// <summary>Micro đang dùng bị rút hoặc không còn là micro mặc định. Không còn cái nào thì ném như lúc rút trước đây.</summary>
    private void Reopen()
    {
        Release();
        var retry = new DeviceRetry();
        retry.Worked();
        while (true)
        {
            try
            {
                Start();
                return;
            }
            catch (Exception ex) when (ex is MicException or COMException or InvalidCastException)
            {
                Release();
                if (retry.Failed() is not { } wait || _closing.IsCancellationRequested) throw new MicException(MicProblem.Lost, ex.GetType().Name);
                _closing.Token.WaitHandle.WaitOne(wait); // app thu nhỏ giữa lúc chờ thì thôi ngay, không giữ luồng giao diện
            }
        }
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
        lock (_sync) Release();
    }

    private void Release()
    {
        if (_client is null) return;
        _client.Stop();
        // Nhả ngay chứ không đợi dọn bộ nhớ: biểu tượng micro trên thanh tác vụ phải tắt theo
        if (_capture is not null) Marshal.FinalReleaseComObject(_capture);
        Marshal.FinalReleaseComObject(_client);
        (_capture, _client) = (null, null);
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
