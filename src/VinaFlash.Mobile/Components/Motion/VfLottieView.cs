using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SkiaSharp.Extended.UI.Controls;

namespace VinaFlash.Mobile.Components;

/// <summary>Hoạt họa có các đoạn đặt tên. Màn hình chỉ biết giao diện này, để sau đổi bộ phát mà không phải sửa màn hình.</summary>
public interface IVfAnimationView
{
    /// <summary>Phát một đoạn tới hết rồi đứng ở khung cuối.</summary>
    Task PlayAsync(string segment, CancellationToken skip = default);

    /// <summary>Lặp một đoạn cho tới khi phát đoạn khác.</summary>
    void Loop(string segment);

    /// <summary>Đứng yên ở khung đầu của đoạn.</summary>
    void Hold(string segment);
}

/// <summary>
/// Phát file Lottie trong Resources/Raw/anim. Tên đoạn và bảng màu nằm ngay trong file (markers, meta.palettes),
/// sinh từ tools/animation/build.py.
/// </summary>
public sealed class VfLottieView : SKLottieView, IVfAnimationView
{
    private sealed record Clip(byte[] Json, double Fps, IReadOnlyDictionary<string, (double Start, double Frames)> Segments);

    private static readonly ConcurrentDictionary<string, Task<Clip>> Cache = new();

    private readonly Task<Clip> _clip;
    private readonly TaskCompletionSource _ready = new();
    private double _fps = 60;
    private int _request; // lệnh mới nhất thắng, kể cả khi trùng tên đoạn với lệnh trước

    public VfLottieView(string file, string palette = "")
    {
        IsAnimationEnabled = false; // Motion điều khiển khung hình
        RepeatCount = 0;
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        _clip = LoadAsync(file, palette);
        AnimationLoaded += (_, _) => _ready.TrySetResult();
        AnimationFailed += (_, e) =>
        {
            System.Diagnostics.Debug.WriteLine($"Lottie {file}: {e.Exception}");
            _ready.TrySetResult();
        };
        _ = PrepareAsync();
    }

    /// <summary>Nạp sẵn để lần hiện đầu tiên không khựng.</summary>
    public static Task PreloadAsync(string file, string palette = "") => LoadAsync(file, palette);

    /// <summary>Hoạt họa thô để tự vẽ ra ảnh.</summary>
    public static async Task<SkiaSharp.Skottie.Animation> LoadAnimationAsync(string file, string palette = "") =>
        SkiaSharp.Skottie.Animation.Create(new MemoryStream((await LoadAsync(file, palette)).Json))
        ?? throw new InvalidOperationException(file);

    public double SegmentMilliseconds(string segment) =>
        _clip.IsCompletedSuccessfully && _clip.Result.Segments.TryGetValue(segment, out var s) ? s.Frames / _fps * 1000 : 0;

    public Task ReadyAsync() => _ready.Task;

    public async Task PlayAsync(string segment, CancellationToken skip = default)
    {
        int request = ++_request;
        if (await FindAsync(segment) is not { } s || _request != request) return;
        await Motion.RunAsync(this, "lottie", s.Frames / _fps * 1000, t => Seek(s, t), Easing.Linear, skip);
    }

    public async void Loop(string segment)
    {
        int request = ++_request;
        if (await FindAsync(segment) is not { } s || _request != request) return;
        Motion.Loop(this, "lottie", s.Frames / _fps * 1000, t => Seek(s, t));
    }

    public async void Hold(string segment)
    {
        int request = ++_request;
        if (await FindAsync(segment) is not { } s || _request != request) return;
        Motion.Stop(this, "lottie", settle: false);
        Seek(s, 0);
    }

    private void Seek((double Start, double Frames) s, double t)
    {
        // Dừng ngay trước ranh giới để không lọt sang đoạn kế
        double frame = s.Start + Math.Min(s.Frames - 0.02, s.Frames * Math.Clamp(t, 0, 1));
        Progress = TimeSpan.FromSeconds(frame / _fps);
    }

    private async Task<(double Start, double Frames)?> FindAsync(string segment)
    {
        try
        {
            var clip = await _clip;
            await _ready.Task;
            return clip.Segments.TryGetValue(segment, out var s) ? s : null;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            return null;
        }
    }

    private async Task PrepareAsync()
    {
        try
        {
            var clip = await _clip;
            _fps = clip.Fps;
            Source = new SKStreamLottieImageSource { Stream = _ => Task.FromResult<Stream?>(new MemoryStream(clip.Json, writable: false)) };
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            _ready.TrySetResult();
        }
    }

    private static Task<Clip> LoadAsync(string file, string palette) => Cache.GetOrAdd($"{file}|{palette}", async _ =>
    {
        await using var stream = await FileSystem.OpenAppPackageFileAsync($"anim/{file}.json");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string text = await reader.ReadToEndAsync();
        return await Task.Run(() => Parse(text, palette));
    });

    private static Clip Parse(string text, string palette)
    {
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        var segments = root.GetProperty("markers").EnumerateArray().ToDictionary(
            m => m.GetProperty("cm").GetString()!,
            m => (m.GetProperty("tm").GetDouble(), m.GetProperty("dr").GetDouble()));

        // Đổi màu bằng một lượt thay chữ: mỗi màu trong file được ghi với đúng 4 số lẻ
        if (palette.Length > 0 && root.GetProperty("meta").GetProperty("palettes").TryGetProperty(palette, out var colors))
        {
            var map = colors.EnumerateObject().ToDictionary(c => c.Name, c => c.Value.GetString()!);
            text = Regex.Replace(text, string.Join('|', map.Keys.Select(Regex.Escape)), m => map[m.Value]);
        }

        return new Clip(Encoding.UTF8.GetBytes(text), root.GetProperty("fr").GetDouble(), segments);
    }
}
