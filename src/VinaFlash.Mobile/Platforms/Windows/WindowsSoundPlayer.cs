using System.Runtime.InteropServices;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Platforms.Windows;
using static VinaFlash.Mobile.Platforms.Windows.Wasapi;

namespace VinaFlash.Mobile.Services.Rewards;

/// <summary>
/// Các tiếng nằm sẵn trong bộ nhớ dưới dạng sóng âm thô, tự trộn rồi ghi thẳng ra loa nên kêu cùng lúc với hình.
/// MediaPlayer phải mở và giải mã lại tệp mỗi lần, đo được trễ từ 300 đến 450 ms.
/// </summary>
internal sealed class SoundPlayer : ISoundPlayer
{
    private const int Rate = 44100;

    /// <summary>25 ms: ngắn cho kịp hình nhưng đủ để máy bận không làm tiếng đứt.</summary>
    private const long Buffer = 250_000;

    /// <summary>
    /// Đánh thức loa mất chừng 0,4 giây, nên giữ mở trong lúc đang học; lâu không có tiếng thì trả cho Windows.
    /// Lần kêu sau mở lại theo loa đang dùng.
    /// </summary>
    private const int KeepOpenMs = 30_000;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, short[]> _sounds = new();
    private readonly Dictionary<int, Voice> _voices = [];
    private readonly object _sync = new();
    private bool _running;
    private long _usedAt;

    public bool IsSilentMode => false;

    public void Load(string file)
    {
        if (_sounds.ContainsKey(file)) return;
        using var source = FileSystem.OpenAppPackageFileAsync($"sfx/{file}.wav").GetAwaiter().GetResult();
        using var copy = new MemoryStream();
        source.CopyTo(copy);
        _sounds[file] = Samples(copy.ToArray());
    }

    /// <summary>Tệp do tools/audio/build.py dựng: 44,1 kHz, một kênh, 16 bit. Chỉ cần tìm đúng đoạn "data".</summary>
    private static short[] Samples(byte[] wav)
    {
        for (int at = 12; at + 8 <= wav.Length;)
        {
            int length = BitConverter.ToInt32(wav, at + 4);
            if (wav.AsSpan(at, 4).SequenceEqual("data"u8)) return MemoryMarshal.Cast<byte, short>(wav.AsSpan(at + 8, Math.Min(length, wav.Length - at - 8))).ToArray();
            at += 8 + length + length % 2;
        }

        throw new InvalidDataException("No data chunk.");
    }

    public void Play(int voice, string file, double volume)
    {
        // Chưa nạp xong thì bỏ qua: một tiếng kêu muộn còn khó chịu hơn không kêu
        if (!_sounds.TryGetValue(file, out var samples)) return;
        lock (_sync) _voices[voice] = new Voice(samples) { Volume = volume, Now = volume };
        Wake();
    }

    public void Wake()
    {
        lock (_sync)
        {
            _usedAt = Environment.TickCount64;
            if (_running) return;
            _running = true;
        }

        new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "VinaFlash sound" }.Start();
    }

    public void SetVolume(int voice, double volume)
    {
        lock (_sync)
        {
            if (_voices.TryGetValue(voice, out var playing)) playing.Volume = volume;
        }
    }

    public void Stop(int voice)
    {
        lock (_sync)
        {
            if (_voices.TryGetValue(voice, out var playing)) playing.Volume = -1;
        }
    }

    public void StopAll()
    {
        lock (_sync)
        {
            foreach (var playing in _voices.Values) playing.Volume = -1;
        }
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
                    // Có tiếng mới đúng lúc vừa trả loa, hoặc vừa đổi sang loa khác
                    if (_voices.Count > 0 || Environment.TickCount64 - _usedAt < KeepOpenMs) continue;
                    _running = false;
                    return;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
                if (retry.Failed() is { } wait)
                {
                    Thread.Sleep(wait); // vừa rút tai nghe, Windows đang chọn loa khác
                    continue;
                }

                // Không có loa: bỏ các tiếng đang kêu, lần sau mở lại theo thiết bị mới
                lock (_sync)
                {
                    _voices.Clear();
                    _running = false;
                }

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
        try
        {
            var format = WaveFormat.Mono(Rate);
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
                    if (Mix(mix.AsSpan(0, room))) Volatile.Write(ref _usedAt, Environment.TickCount64);
                    Check(speaker.GetBuffer(room, out nint data));
                    Marshal.Copy(mix, 0, data, room);
                    Check(speaker.ReleaseBuffer(room, 0));
                }

                if (!started) Check(client.Start());
                if (!started) Note("speaker open");
                started = true;
                retry.Worked();
                turn.WaitOne(100);
            }

            client.Stop();
            Note("speaker closed");
        }
        finally
        {
            if (speaker is not null) Marshal.FinalReleaseComObject(speaker);
            Marshal.FinalReleaseComObject(client);
        }
    }

    /// <summary>Chỉ bản thử ghi lại lúc loa mở và đóng.</summary>
    private static void Note(string text)
    {
#if VF_LAB
        if (Environment.GetEnvironmentVariable("VF_LOG") is { Length: > 0 } log)
            Views.DevTools.LabMemory.Write(log, $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} {text}{Environment.NewLine}");
#endif
    }

    /// <summary>Trộn mọi tiếng đang kêu. Trả về false khi không còn tiếng nào.</summary>
    private bool Mix(Span<short> into)
    {
        lock (_sync)
        {
            if (_voices.Count == 0)
            {
                into.Clear();
                return false;
            }

            // Âm lượng đổi dần trong chừng 6 ms, đổi ngay thì nghe tiếng "tách"
            const double step = 1.0 / 256;
            for (int i = 0; i < into.Length; i++)
            {
                double sum = 0;
                foreach (var playing in _voices.Values)
                {
                    if (playing.At >= playing.Samples.Length) continue;
                    double goal = Math.Max(0, playing.Volume);
                    playing.Now += Math.Clamp(goal - playing.Now, -step, step);
                    sum += playing.Samples[playing.At++] * playing.Now;
                }

                into[i] = (short)Math.Clamp(sum, short.MinValue, short.MaxValue);
            }

            foreach (var (id, playing) in _voices.ToArray())
            {
                if (playing.At >= playing.Samples.Length || (playing.Volume < 0 && playing.Now <= 0)) _voices.Remove(id);
            }

            return true;
        }
    }

    private static void Check(int result)
    {
        if (result < 0) throw new COMException("WASAPI", result);
    }

    private sealed class Voice(short[] samples)
    {
        public short[] Samples => samples;
        public int At;

        /// <summary>Mức đang muốn tới; âm nghĩa là nhỏ dần rồi dừng.</summary>
        public double Volume;
        public double Now;
    }
}
