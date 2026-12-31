using System.Runtime.InteropServices;
using VinaFlash.Application.Effects;
using Windows.Media.Core;
using Windows.Media.SpeechSynthesis;
using static VinaFlash.Mobile.Platforms.Windows.Wasapi;

namespace VinaFlash.Mobile.Platforms.Windows.Speech;

/// <summary>
/// Giọng đọc nhiều câu nối nhau trên Windows: bộ đọc có sẵn tạo tiếng, app tự phát ra loa.
/// Nhờ giữ dữ liệu tiếng nên biết đang đọc tới từ nào và miệng Bông mở bao nhiêu.
/// </summary>
/// <param name="firstRate">Tần số của câu đầu, để loa mở sẵn khỏi phải mở lại.</param>
internal sealed class WindowsVoice(int firstRate)
{
    // Lazy tạo lớp này bằng hàm dựng không tham số
    public WindowsVoice() : this(16000)
    {
    }

    /// <summary>Đủ dày để máy bận không đứt tiếng, đủ mỏng để ngắt lời là im ngay.</summary>
    private const long Buffer = 400_000;

    /// <summary>Loa mất chừng 0,4 giây để tỉnh, nên giữ mở trong lúc còn trò chuyện.</summary>
    private const int KeepOpenMs = 30_000;

    private sealed class Clip(short[] samples, int rate, Action started, List<(double At, int Start, int Length)> words, Action<int, int> word)
    {
        public short[] Samples => samples;
        public int Rate => rate;
        public Action Started => started;
        public List<(double At, int Start, int Length)> Words => words;
        public Action<int, int> Word => word;
        public MouthTrack Mouth { get; } = new();
        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int At, NextWord;
    }

    private readonly object _sync = new();
    private readonly LinkedList<Clip> _clips = [];
    // Tạo lúc cần: loa phát được tệp thu sẵn cả trên máy không có bộ đọc nào
    private SpeechSynthesizer? _maker;
    private readonly SemaphoreSlim _making = new(1, 1);
    private bool _running;
    private int _rate = firstRate;
    private long _usedAt;
    private Task _last = Task.CompletedTask;

    public double? MouthNow
    {
        get
        {
            lock (_sync)
            {
                // Tiếng vừa ghi còn nằm trong bộ đệm của loa một lúc mới ra ngoài
                return _clips.First?.Value is { At: > 0 } clip ? clip.Mouth.At(clip.At * 1000.0 / clip.Rate - Buffer / 10_000) : null;
            }
        }
    }

    public bool Use(string language, double rate, double pitch)
    {
        try
        {
            return Choose(language, rate, pitch);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message); // Windows thiếu bộ đọc
            return false;
        }
    }

    private bool Choose(string language, double rate, double pitch)
    {
        MissingParts.Check("giong");
        var voice = SpeechSynthesizer.AllVoices.Where(v => v.Language.StartsWith(language[..2], StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(v => v.Language.Equals(language, StringComparison.OrdinalIgnoreCase)).ThenByDescending(v => v.Gender == VoiceGender.Female).FirstOrDefault();
        if (voice is null) return false;
        _maker ??= new SpeechSynthesizer();
        if (_maker.Voice.Id != voice.Id) _maker.Voice = voice;
        _maker.Options.SpeakingRate = Math.Clamp(rate, 0.5, 3);
        _maker.Options.AudioPitch = Math.Clamp(pitch, 0, 2);
        _maker.Options.IncludeWordBoundaryMetadata = true;
        return true;
    }

    /// <summary>Tạo tiếng cho một câu rồi xếp vào hàng. Trả về ngay khi đã xếp, không đợi đọc xong.</summary>
    public async Task<bool> QueueAsync(string text, Action started, Action<int, int> word, CancellationToken ct)
    {
        await _making.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Wake();
            using var stream = await _maker!.SynthesizeTextToStreamAsync(text).AsTask(ct).ConfigureAwait(false);
            var words = new List<(double, int, int)>();
            foreach (var cue in stream.TimedMetadataTracks.SelectMany(t => t.Cues).OfType<SpeechCue>())
            {
                // Vị trí cuối tính cả chữ cuối
                if (cue is { StartPositionInInput: { } from, EndPositionInInput: { } to } && to >= from) words.Add((cue.StartTime.TotalMilliseconds, from, Math.Min(to + 1, text.Length) - from));
            }

            using var copy = new MemoryStream();
            await stream.AsStreamForRead().CopyToAsync(copy, ct).ConfigureAwait(false);
            var (samples, rate) = Read(copy.ToArray());
            if (samples.Length == 0) return false;
            var clip = new Clip(samples, rate, started, words, word);
            clip.Mouth.Start(rate, 1);
            clip.Mouth.Add(samples);
            lock (_sync)
            {
                ct.ThrowIfCancellationRequested();
                _rate = rate;
                _clips.AddLast(clip);
                _last = clip.Done.Task;
            }

            Wake();
            return true;
        }
        finally
        {
            _making.Release();
        }
    }

    /// <summary>Phát ngay một đoạn đã có sẵn sóng âm, bỏ mọi câu đang chờ.</summary>
    public void Queue(short[] samples, int rate, Action started)
    {
        Silence();
        var clip = new Clip(samples, rate, started, [], (_, _) => { });
        clip.Mouth.Start(rate, 1);
        clip.Mouth.Add(samples);
        lock (_sync)
        {
            _rate = rate;
            _clips.AddLast(clip);
            _last = clip.Done.Task;
        }

        Wake();
    }

    /// <summary>Chờ mọi câu trong hàng đọc xong.</summary>
    public Task EmptyAsync(CancellationToken ct)
    {
        lock (_sync) return _last.WaitAsync(TimeSpan.FromSeconds(90), ct);
    }

    public void Silence()
    {
        lock (_sync)
        {
            foreach (var clip in _clips) clip.Done.TrySetResult();
            _clips.Clear();
        }
    }

    /// <summary>Mở loa trước khi cần.</summary>
    public void Wake()
    {
        lock (_sync)
        {
            _usedAt = Environment.TickCount64;
            if (_running) return;
            _running = true;
        }

        new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "VinaFlash voice" }.Start();
    }

    private void Run()
    {
        var retry = new DeviceRetry();
        while (true)
        {
            try
            {
                Pour(retry);
                lock (_sync)
                {
                    if (_clips.Count > 0 || Environment.TickCount64 - _usedAt < KeepOpenMs) continue;
                    _running = false;
                    return;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
                if (retry.Failed() is { } wait)
                {
                    Thread.Sleep(wait); // vừa rút tai nghe, Windows đang chọn loa khác: câu đang đọc còn nguyên chỗ dở
                    continue;
                }

                // Không có loa: bỏ các câu đang chờ, chữ vẫn còn trên màn hình
                Silence();
                lock (_sync) _running = false;
                return;
            }
        }
    }

    private void Pour(DeviceRetry retry)
    {
        int turnOfDevice = DefaultDevices.Speaker.Turn;
        Check(((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(Render, 0, out var device));
        var kind = typeof(IAudioClient).GUID;
        Check(device.Activate(ref kind, 23, 0, out object opened));
        var client = (IAudioClient)opened;
        IAudioRenderClient? speaker = null;
        using var turn = new AutoResetEvent(false);
        int rate = _rate;
        try
        {
            var format = WaveFormat.Mono(rate);
            Check(client.Initialize(0, AutoConvert | EventDriven, Buffer, 0, ref format, 0));
            Check(client.SetEventHandle(turn.SafeWaitHandle.DangerousGetHandle()));
            Check(client.GetBufferSize(out int size));
            var service = typeof(IAudioRenderClient).GUID;
            Check(client.GetService(ref service, out object render));
            speaker = (IAudioRenderClient)render;
            var mix = new short[size];
            bool started = false;
            while (DefaultDevices.Speaker.Turn == turnOfDevice && Environment.TickCount64 - Volatile.Read(ref _usedAt) < KeepOpenMs)
            {
                Check(client.GetCurrentPadding(out int waiting));
                int room = size - waiting;
                if (room > 0)
                {
                    if (!Fill(mix.AsSpan(0, room), rate, out bool otherRate) && otherRate)
                    {
                        // Câu tới có tần số khác: đợi loa rút hết rồi mở lại. Rót thêm im lặng thì loa không bao giờ cạn và câu đó im mãi
                        if (waiting == 0 || !started) break;
                        turn.WaitOne(20);
                        continue;
                    }

                    Check(speaker.GetBuffer(room, out nint data));
                    Marshal.Copy(mix, 0, data, room);
                    Check(speaker.ReleaseBuffer(room, 0));
                }

                if (!started) Check(client.Start());
                started = true;
                retry.Worked();
                turn.WaitOne(100);
            }

            client.Stop();
        }
        finally
        {
            if (speaker is not null) Marshal.FinalReleaseComObject(speaker);
            Marshal.FinalReleaseComObject(client);
        }
    }

    /// <summary>Rót tiếng của các câu nối nhau. Câu kế có tần số khác thì báo để mở lại loa.</summary>
    private bool Fill(Span<short> into, int rate, out bool otherRate)
    {
        otherRate = false;
        List<Action>? tell = null;
        lock (_sync)
        {
            int put = 0;
            while (put < into.Length && _clips.First is { } first)
            {
                var clip = first.Value;
                if (clip.Rate != rate)
                {
                    otherRate = true;
                    break;
                }

                if (clip.At == 0) (tell ??= []).Add(clip.Started);
                int n = Math.Min(into.Length - put, clip.Samples.Length - clip.At);
                clip.Samples.AsSpan(clip.At, n).CopyTo(into[put..]);
                put += n;
                clip.At += n;
                double now = clip.At * 1000.0 / clip.Rate;
                while (clip.NextWord < clip.Words.Count && clip.Words[clip.NextWord].At <= now)
                {
                    var (_, start, length) = clip.Words[clip.NextWord++];
                    (tell ??= []).Add(() => clip.Word(start, length));
                }

                if (clip.At < clip.Samples.Length) continue;
                _clips.RemoveFirst();
                clip.Done.TrySetResult();
            }

            into[put..].Clear();
            if (put > 0) _usedAt = Environment.TickCount64;
            else if (tell is null) return false;
        }

        if (tell is not null) foreach (var one in tell) one();
        return true;
    }

    /// <summary>Lấy mẫu và tần số từ tệp WAV trong bộ nhớ, bỏ khoảng lặng dài mà bộ đọc hay chèn ở cuối câu.</summary>
    internal static (short[] Samples, int Rate) Read(byte[] wav)
    {
        int rate = 16000;
        for (int at = 12; at + 8 <= wav.Length;)
        {
            int length = BitConverter.ToInt32(wav, at + 4);
            if (wav.AsSpan(at, 4).SequenceEqual("fmt "u8)) rate = BitConverter.ToInt32(wav, at + 12);
            if (wav.AsSpan(at, 4).SequenceEqual("data"u8))
            {
                var all = MemoryMarshal.Cast<byte, short>(wav.AsSpan(at + 8, Math.Min(length, wav.Length - at - 8) & ~1));
                int end = all.Length;
                while (end > 0 && Math.Abs((int)all[end - 1]) < 60) end--;
                return (all[..Math.Min(all.Length, end + rate * 28 / 100)].ToArray(), rate);
            }

            at += 8 + length + length % 2;
        }

        return ([], rate);
    }

    private static void Check(int result)
    {
        if (result < 0) throw new COMException("WASAPI", result);
    }
}
