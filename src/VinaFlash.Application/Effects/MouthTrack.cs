using System.Runtime.InteropServices;
using VinaFlash.Application.Speaking;

namespace VinaFlash.Application.Effects;

/// <summary>
/// Độ mở miệng lấy từ chính âm thanh sắp phát: mỗi 30 ms một mức, 0 là ngậm, 1 là mở hết.
/// Ghi từ luồng tạo tiếng, đọc từ luồng vẽ.
/// </summary>
public sealed class MouthTrack
{
    public const double WindowMs = 30;

    // Giọng đọc máy có độ to đều, nên khoảng này hợp với mọi giọng đã đo
    private const double Shut = -42, Wide = -16;

    private readonly object _sync = new();
    private readonly List<float> _open = [];
    private readonly List<short> _rest = [];
    private int _window;

    public void Start(int sampleRate, int channels)
    {
        lock (_sync)
        {
            _window = Math.Max(1, (int)(sampleRate * Math.Max(1, channels) * WindowMs / 1000));
            _open.Clear();
            _rest.Clear();
        }
    }

    public void Add(ReadOnlySpan<byte> pcm16) => Add(MemoryMarshal.Cast<byte, short>(pcm16[..(pcm16.Length & ~1)]));

    public void Add(ReadOnlySpan<short> samples)
    {
        lock (_sync)
        {
            if (_window == 0) return;
            _rest.AddRange(samples);
            int at = 0;
            var all = CollectionsMarshal.AsSpan(_rest);
            for (; at + _window <= all.Length; at += _window)
                _open.Add((float)Math.Clamp((SpeechEndpointer.Decibels(all.Slice(at, _window)) - Shut) / (Wide - Shut), 0, 1));
            _rest.RemoveRange(0, at);
        }
    }

    /// <summary>Miệng mở bao nhiêu ở mili giây này; null là chưa có âm thanh để biết.</summary>
    public double? At(double milliseconds)
    {
        lock (_sync)
        {
            if (_open.Count == 0) return null;
            double at = milliseconds / WindowMs;
            int i = (int)at;
            if (at < 0 || i >= _open.Count) return 0;
            double next = i + 1 < _open.Count ? _open[i + 1] : 0;
            return _open[i] + (next - _open[i]) * (at - i);
        }
    }
}
