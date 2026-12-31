using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;
using VinaFlash.Application.Effects;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Nơi duy nhất chọn hình 3D hay hình phẳng cho những món hiện to: rương đang mở, cúp lên hạng, kim cương nạp xong,
/// ngọn lửa mốc chuỗi. Muốn về hình phẳng thì đặt <see cref="Clay"/> = false; mọi chỗ khác trong app luôn là hình phẳng.
/// </summary>
public static class BigArt
{
    public static bool Clay { get; set; } = true;

    public static IVfAnimationView Chest(string palette) => Clay && ClayChestMotion.Woods.ContainsKey(palette) ? new ClayChest(palette) : new VfLottieView("chest", palette);

    public static IVfAnimationView Cup(string tier) => Clay ? new ClayCup(tier) : new VfLottieView("cup", tier);

    public static IVfAnimationView Flame() => Clay ? new ClayFlame() : new VfLottieView("flame");

    /// <summary>Kim cương vào ví: viên đá 3D, hoặc chiếc ví phẳng.</summary>
    public static IVfAnimationView Purchase() => Clay ? new ClayGem() : new VfLottieView("wallet");

    /// <summary>Món lạ không có hình riêng. Trên màn có rương 3D thì không hiện thêm rương phẳng.</summary>
    public static string UnknownItem => Clay ? VfIcons.Gift : VfIcons.Chest;
}

/// <summary>
/// Vẽ ảnh 3D đã kết xuất sẵn (tools/3d) và cho nó chuyển động bằng phép biến hình: mỗi khung chỉ là một lần dán ảnh, nhẹ hơn vẽ vector.
/// Tọa độ khi vẽ luôn là ô vuông 512. Ảnh được trả bộ nhớ ngay khi rời màn hình.
/// </summary>
public abstract class ClayView : SKCanvasView, IVfAnimationView
{
    protected const float Side = 512;
    protected static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear);

    private readonly string[] _files;
    private Task _loading;
    private SKImage[]? _images;
    private int _request; // lệnh mới nhất thắng, như VfLottieView
    private int _pixels;

    protected ClayView(params string[] files)
    {
        _files = files;
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        _loading = LoadAsync();
        Loaded += (_, _) =>
        {
            if (_images is null && _loading.IsCompleted) _loading = LoadAsync();
        };
        Unloaded += (_, _) =>
        {
            var old = _images;
            _images = null;
            foreach (var image in old ?? []) image.Dispose();
        };
    }

    public Task ReadyAsync() => _loading;

    /// <summary>Độ dài một đoạn, 0 nếu không có.</summary>
    protected abstract double Milliseconds(string segment);

    protected abstract void Pose(string segment, double t);

    protected abstract void Draw(SKCanvas canvas, SKImage[] images);

    public async Task PlayAsync(string segment, CancellationToken skip = default)
    {
        int request = ++_request;
        await _loading;
        if (_request != request || Milliseconds(segment) is not (> 0 and var length)) return;
        await Motion.RunAsync(this, "clay", length, t => Show(segment, t), Easing.Linear, skip);
    }

    public void Loop(string segment) => Repeat(segment, null);

    public void Loop(string segment, bool rests) => Repeat(segment, rests);

    private void Repeat(string segment, bool? rests) => Safely.Run(async () =>
    {
        int request = ++_request;
        await _loading;
        if (_request == request && Milliseconds(segment) is > 0 and var length) Motion.Loop(this, "clay", length, t => Show(segment, t), laps: rests is { } said ? said ? Motion.Laps(length) : 0 : null);
    });

    public void Hold(string segment)
    {
        _request++;
        Motion.Stop(this, "clay", settle: false);
        Show(segment, 0);
    }

    private void Show(string segment, double t)
    {
        Pose(segment, t);
        InvalidateSurface();
    }

    private async Task LoadAsync()
    {
        try
        {
            var data = new List<byte[]>();
            foreach (string file in _files)
            {
                await using var stream = await FileSystem.OpenAppPackageFileAsync($"clay/{file}.webp");
                using var copy = new MemoryStream();
                await stream.CopyToAsync(copy);
                data.Add(copy.ToArray());
            }

            // Giải nén trước ở luồng nền để khung đầu tiên không khựng
            LabSeen.Note("Clay", string.Join(' ', _files));
            _images = await Task.Run(() => data.Select(bytes =>
            {
                using var packed = SKImage.FromEncodedData(bytes);
                return packed.ToRasterImage(true);
            }).ToArray());
            InvalidateSurface();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        base.OnPaintSurface(e);
        var canvas = e.Surface.Canvas;
        canvas.Clear();
        if (_images is not { } images || Math.Min(e.Info.Width, e.Info.Height) < 16) return;
        float scale = Math.Min(e.Info.Width, e.Info.Height) / Side;
        _pixels = (int)Math.Ceiling(Side * scale * Largest);
        canvas.Translate((e.Info.Width - Side * scale) / 2, (e.Info.Height - Side * scale) / 2);
        canvas.Scale(scale);
        Draw(canvas, images);
    }

    /// <summary>Ảnh vẽ to nhất bằng bao nhiêu phần khung.</summary>
    protected virtual float Largest => 1;

    /// <summary>
    /// Ảnh thứ <paramref name="index"/>, thu về đúng cỡ trên màn hình ở lần dùng đầu. Thu nhỏ lại từ ảnh gốc ở mọi khung hình
    /// tốn CPU hơn cả hoạt họa phẳng, còn giữ ảnh gốc thì tốn bộ nhớ.
    /// </summary>
    protected SKImage Fit(SKImage[] images, int index)
    {
        var image = images[index];
        if (image.Width <= _pixels * 1.15) return image;
        using var surface = SKSurface.Create(new SKImageInfo(_pixels, _pixels, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.DrawImage(image, new SKRect(0, 0, _pixels, _pixels), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        images[index] = surface.Snapshot();
        image.Dispose();
        return images[index];
    }

    // ---------------------------------------------------------------- Nét vẽ dùng chung

    /// <summary>Vầng sáng tròn mờ dần ra ngoài.</summary>
    protected static void Glow(SKCanvas canvas, float x, float y, float radius, SKColor color, double strength, SKBlendMode blend = SKBlendMode.SrcOver)
    {
        if (strength <= 0.01) return;
        using var paint = new SKPaint { BlendMode = blend };
        paint.Shader = SKShader.CreateRadialGradient(new(x, y), radius, [color.WithAlpha((byte)(255 * Math.Min(1, strength))), color.WithAlpha(0)], SKShaderTileMode.Clamp);
        canvas.DrawCircle(x, y, radius, paint);
    }

    /// <summary>Bóng đổ dưới chân, mép mờ. Đủ nhạt để đẹp trên cả nền sáng lẫn nền tối.</summary>
    protected static void GroundShade(SKCanvas canvas, float x, float y, float width, float height, double strength = 0.3)
    {
        canvas.Save();
        canvas.Translate(x, y);
        canvas.Scale(1, height / width);
        Glow(canvas, 0, 0, width / 2, SKColors.Black, strength);
        canvas.Restore();
    }

    /// <summary>Dán ảnh, kèm vệt sáng quét chéo khi <paramref name="shine"/> nằm giữa 0 và 1.</summary>
    protected static void Paste(SKCanvas canvas, SKImage image, double shine = 0)
    {
        var area = new SKRect(0, 0, Side, Side);
        if (shine is <= 0 or >= 1)
        {
            canvas.DrawImage(image, area, Smooth);
            return;
        }

        canvas.SaveLayer();
        canvas.DrawImage(image, area, Smooth);
        float x = (float)(-160 + (Side + 320) * shine);
        using var paint = new SKPaint { BlendMode = SKBlendMode.SrcATop };
        paint.Shader = SKShader.CreateLinearGradient(new(x - 60, 0), new(x + 60, 45), [SKColors.White.WithAlpha(0), SKColors.White.WithAlpha(150), SKColors.White.WithAlpha(0)], SKShaderTileMode.Clamp);
        canvas.DrawRect(area, paint);
        canvas.Restore();
    }

    /// <summary>Ngôi sao bốn cánh lấp lánh; <paramref name="phase"/> chạy từ 0 tới 1 thì sáng lên rồi tắt.</summary>
    protected static void Twinkle(SKCanvas canvas, float x, float y, float size, double phase)
    {
        double k = Math.Sin(Math.PI * (phase - Math.Floor(phase)));
        float r = (float)(size * k), thin = r * 0.22f;
        if (r < 1) return;
        using var star = new SKPath();
        star.MoveTo(x, y - r);
        for (int i = 1; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            float reach = i % 2 == 0 ? r : thin * 1.4f;
            star.LineTo(x + (float)Math.Sin(a) * reach, y - (float)Math.Cos(a) * reach);
        }

        star.Close();
        using var paint = new SKPaint { Color = new SKColor(0xFF, 0xF3, 0xC4, (byte)(255 * k)), IsAntialias = true };
        canvas.DrawPath(star, paint);
    }

    protected static readonly SKColor Gold = new(0xFF, 0xD8, 0x4D);
}

/// <summary>Rương 3D: ảnh theo góc nắp, thân nhún và lắc quanh đáy.</summary>
public sealed class ClayChest(string palette)
    : ClayView([.. Enumerable.Range(0, ClayChestMotion.LidFrames.Count).Select(i => $"chest-{ClayChestMotion.Woods[palette]}-{i:00}")])
{
    private const float FootX = 248, FootY = 436, MouthY = 292;

    private ChestPose _pose = new(0, 1, 1, 0, 0);
    private double _sparkle = -1;

    protected override double Milliseconds(string segment) => ClayChestMotion.Milliseconds(segment);

    protected override void Pose(string segment, double t)
    {
        _pose = ClayChestMotion.At(segment, t);
        _sparkle = segment == "idle_open" ? t : -1;
    }

    protected override void Draw(SKCanvas canvas, SKImage[] images)
    {
        GroundShade(canvas, FootX + 4, FootY + 4, (float)(390 * _pose.ScaleX), 74, 0.5);
        double open = Math.Min(1, _pose.Lid / 60);
        Glow(canvas, FootX, MouthY - 40, 220, Gold, 0.55 * _pose.Glow * open);

        canvas.Save();
        canvas.Translate(FootX, FootY);
        canvas.RotateDegrees((float)_pose.Turn);
        canvas.Scale((float)_pose.ScaleX, (float)_pose.ScaleY);
        canvas.Translate(-FootX, -FootY);
        Paste(canvas, Fit(images, ClayChestMotion.FrameFor(_pose.Lid)));
        // Ánh sáng tràn qua miệng rương, đè nhẹ lên lòng nắp
        Glow(canvas, FootX, MouthY, (float)(60 + 90 * open), Gold, _pose.Glow * (0.25 + 0.3 * open), SKBlendMode.Plus);
        canvas.Restore();

        if (_sparkle < 0) return;
        Twinkle(canvas, 92, 214, 26, _sparkle * 2 + 0.1);
        Twinkle(canvas, 424, 170, 32, _sparkle + 0.4);
        Twinkle(canvas, 252, 66, 24, _sparkle * 2 + 0.7);
    }
}

/// <summary>Cúp 3D: vỡ thành mảnh sáng, mảnh sáng ghép lại thành cúp, rồi lơ lửng có vệt sáng quét qua.</summary>
public sealed class ClayCup(string tier) : ClayView($"cup-{tier}")
{
    /// <summary>Chừa chỗ quanh cúp cho mảnh vỡ bay; trang đặt khung to hơn tương ứng.</summary>
    public const float Fill = 0.62f;

    private const int Cells = 6;

    protected override float Largest => Fill * 1.2f;

    private static readonly (SKPoint[] Corners, SKPoint Center, SKPoint Away, float Turn)[] Shards = Cut();

    private double _burst, _white, _scale = 1, _turn, _lift, _shine;

    protected override double Milliseconds(string segment) => segment switch { "idle" => 3500, "shatter" => 800, "assemble" => 1400, _ => 0 };

    protected override void Pose(string segment, double t)
    {
        (_burst, _white, _scale, _turn, _lift, _shine) = (0, 0, 1, 0, 0, 0);
        switch (segment)
        {
            case "shatter":
                // Rung lên, phồng nhẹ rồi vỡ
                double hold = Math.Clamp(t / 0.4, 0, 1);
                _scale = 1 + 0.07 * hold * hold;
                _turn = t < 0.4 ? 2.4 * hold * Math.Sin(hold * 8 * Math.PI) : 0;
                _burst = t < 0.4 ? 0 : 1 - Math.Pow(1 - (t - 0.4) / 0.6, 3);
                _white = Keyframes.At(t, (0.2, 0), (0.42, 0.55), (1, 0.9));
                break;
            case "assemble":
                // Ghép xong ở mốc 367 ms, đúng lúc có tiếng và pháo giấy
                const double Joined = 367.0 / 1400;
                _burst = t < Joined ? 1 - Math.Pow(t / Joined, 2.2) : 0;
                _white = Keyframes.At(t, (0, 0.9), (Joined, 0.75), (Joined + 0.14, 0));
                _scale = Keyframes.At(t, (Joined - 0.02, 0.96), (Joined + 0.08, 1.2), (Joined + 0.2, 0.95), (Joined + 0.32, 1.03), (Joined + 0.44, 1));
                _shine = (t - 0.62) / 0.36;
                break;
            case "idle":
                _lift = -9 * (1 - Math.Cos(t * Math.Tau)) / 2;
                _shine = (t - 0.55) / 0.25;
                break;
        }
    }

    protected override void Draw(SKCanvas canvas, SKImage[] images)
    {
        const float Middle = Side / 2;
        if (_burst < 0.5) GroundShade(canvas, Middle, 412, (float)(210 + 4 * _lift), 34, 0.45 * (1 - _burst * 2));
        canvas.Translate(Middle, Middle + (float)_lift);
        canvas.Scale(Fill * (float)_scale);
        canvas.RotateDegrees((float)_turn);
        canvas.Translate(-Middle, -Middle);
        if (_burst > 0)
        {
            Glow(canvas, Middle, Middle, 260, Gold, 0.5 * _burst);
            DrawShards(canvas, Fit(images, 0));
            return;
        }

        if (_white <= 0.01)
        {
            Paste(canvas, Fit(images, 0), _shine);
            return;
        }

        using var paint = new SKPaint { ColorFilter = Whiten(_white) };
        canvas.DrawImage(Fit(images, 0), new SKRect(0, 0, Side, Side), Smooth, paint);
    }

    private static SKColorFilter Whiten(double amount) => SKColorFilter.CreateBlendMode(new SKColor(0xFF, 0xF7, 0xDA, (byte)(255 * amount)), SKBlendMode.SrcATop);

    private void DrawShards(SKCanvas canvas, SKImage image)
    {
        var places = new SKPoint[Shards.Length * 3];
        var colors = new SKPoint[Shards.Length * 3];
        float far = (float)_burst, size = 1 - 0.5f * far;
        for (int i = 0; i < Shards.Length; i++)
        {
            var (corners, center, away, turn) = Shards[i];
            var (sin, cos) = MathF.SinCos(turn * far);
            for (int j = 0; j < 3; j++)
            {
                float x = (corners[j].X - center.X) * size, y = (corners[j].Y - center.Y) * size;
                places[i * 3 + j] = new(center.X + away.X * far + x * cos - y * sin, center.Y + away.Y * far + x * sin + y * cos);
                float zoom = image.Width / Side;
                colors[i * 3 + j] = new(corners[j].X * zoom, corners[j].Y * zoom);
            }
        }

        using var vertices = SKVertices.CreateCopy(SKVertexMode.Triangles, places, colors, null);
        using var paint = new SKPaint { Shader = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, Smooth), ColorFilter = Whiten(_white), IsAntialias = true };
        canvas.DrawVertices(vertices, SKBlendMode.Modulate, paint);
    }

    /// <summary>Cắt ô vuông thành lưới tam giác lệch ngẫu nhiên; mỗi mảnh nhớ hướng bay và góc xoay riêng.</summary>
    private static (SKPoint[], SKPoint, SKPoint, float)[] Cut()
    {
        var random = new Random(11);
        var grid = new SKPoint[Cells + 1, Cells + 1];
        const float Step = Side / Cells;
        for (int x = 0; x <= Cells; x++)
        {
            for (int y = 0; y <= Cells; y++)
            {
                bool inside = x is > 0 and < Cells && y is > 0 and < Cells;
                grid[x, y] = new(x * Step + (inside ? Jitter(0.55f) : 0), y * Step + (inside ? Jitter(0.55f) : 0));
            }
        }

        var shards = new List<(SKPoint[], SKPoint, SKPoint, float)>();
        for (int x = 0; x < Cells; x++)
        {
            for (int y = 0; y < Cells; y++)
            {
                Add(grid[x, y], grid[x + 1, y], grid[x, y + 1]);
                Add(grid[x + 1, y], grid[x + 1, y + 1], grid[x, y + 1]);
            }
        }

        return [.. shards];

        float Jitter(float part) => (random.NextSingle() - 0.5f) * Step * part;

        void Add(SKPoint a, SKPoint b, SKPoint c)
        {
            var center = new SKPoint((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3);
            float push = 0.35f + random.NextSingle() * 0.45f;
            shards.Add(([a, b, c], center, new((center.X - Side / 2) * push + Jitter(0.6f), (center.Y - Side / 2) * push + Jitter(0.6f)), (random.NextSingle() - 0.5f) * 5));
        }
    }
}

/// <summary>Kim cương 3D rơi xuống khi nạp xong, dằn một cái rồi lơ lửng.</summary>
public sealed class ClayGem() : ClayView("gem")
{
    private double _scale = 1, _turn, _lift, _alpha = 1, _shine, _sparkle = -1;

    protected override double Milliseconds(string segment) => segment switch { "arrive" => 1100, "idle" => 3200, _ => 0 };

    protected override void Pose(string segment, double t)
    {
        (_scale, _turn, _lift, _alpha, _shine, _sparkle) = (1, 0, 0, 1, 0, -1);
        if (segment == "arrive")
        {
            double fall = t * 1100 / 560;
            _alpha = Math.Min(1, fall * 5);
            _scale = Keyframes.At(fall, (0, 1.5), (0.36, 0.84), (0.6, 1.08), (0.8, 0.98), (1, 1));
            _turn = Keyframes.At(fall, (0, -14), (0.36, 5), (0.6, -3), (1, 0));
            _lift = Keyframes.At(fall, (0, -150), (0.36, 0));
            _shine = (t - 0.5) / 0.48;
            return;
        }

        _lift = -14 * (1 - Math.Cos(t * Math.Tau)) / 2;
        _shine = (t - 0.6) / 0.25;
        _sparkle = t;
    }

    protected override void Draw(SKCanvas canvas, SKImage[] images)
    {
        const float Middle = Side / 2;
        GroundShade(canvas, Middle, 446, (float)(230 + 2 * _lift), 34, 0.2 * _alpha);
        canvas.Save();
        canvas.Translate(Middle, Middle + (float)_lift);
        canvas.Scale(0.96f * (float)_scale);
        canvas.RotateDegrees((float)_turn);
        canvas.Translate(-Middle, -Middle);
        if (_alpha < 1)
        {
            using var faded = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * _alpha)) };
            canvas.DrawImage(Fit(images, 0), new SKRect(0, 0, Side, Side), Smooth, faded);
        }
        else
        {
            Paste(canvas, Fit(images, 0), _shine);
        }

        canvas.Restore();
        if (_sparkle < 0) return;
        Twinkle(canvas, 96, 150, 30, _sparkle * 2 + 0.2);
        Twinkle(canvas, 424, 330, 24, _sparkle * 2 + 0.65);
    }
}

/// <summary>Ngọn lửa 3D: một ảnh duy nhất, lưới ảnh uốn theo sóng nên ngọn lửa đung đưa mượt ở mọi tốc độ khung hình.</summary>
public sealed class ClayFlame() : ClayView("flame")
{
    private const int Rows = 48;
    // Chân lửa nằm ở đâu trong ảnh, và đặt xuống đâu trên khung vẽ
    private const float Foot = 428, Ground = 462, Fill = 0.98f;

    private readonly SKPoint[] _places = new SKPoint[(Rows + 1) * 2], _colors = new SKPoint[(Rows + 1) * 2];
    private double _wide = 1, _tall = 1, _lit, _ice, _wave, _sway, _shiver;

    protected override double Milliseconds(string segment) => segment switch { "idle_off" => 33, "ignite" => 1500, "idle_on" => 2000, "thaw" => 2000, _ => 0 };

    protected override void Pose(string segment, double t)
    {
        (_wide, _tall, _lit, _ice, _wave, _sway, _shiver) = (1, 1, 1, 0, t, 1, 0);
        switch (segment)
        {
            case "idle_off":
                (_lit, _sway) = (0, 0);
                break;
            case "ignite":
                Kindle(t, 0);
                break;
            case "thaw":
                // Đóng băng, rung lên rồi băng tan đúng mốc 1033 ms
                const double Free = 1033.0 / 2000;
                Kindle(Math.Max(0, (t - Free + 0.25) / (1.25 - Free)), 1);
                _shiver = t < Free ? 2.2 * Math.Clamp((t - 0.2) / 0.3, 0, 1) * Math.Sin(t * 90) : 0;
                break;
        }
    }

    /// <summary>Nén xuống rồi bùng lên; lửa bắt màu ở một phần ba đoạn.</summary>
    private void Kindle(double t, double frozen)
    {
        _tall = Keyframes.At(t, (0, 1), (0.2, 0.8), (0.34, 1.2), (0.5, 0.94), (0.66, 1.04), (0.85, 1));
        _wide = Keyframes.At(t, (0, 1), (0.2, 1.12), (0.34, 0.86), (0.5, 1.06), (0.66, 0.98), (0.85, 1));
        _lit = Keyframes.At(t, (0.22, 0), (0.33, 1));
        _ice = frozen * (1 - _lit);
        _sway = Keyframes.At(t, (0.3, 0), (0.7, 1));
    }

    protected override void Draw(SKCanvas canvas, SKImage[] images)
    {
        const float Middle = Side / 2;
        GroundShade(canvas, Middle, Ground - 4, (float)(270 * _wide), 40, 0.3);
        Glow(canvas, Middle, 290, 250, new SKColor(0xFF, 0x96, 0x00), 0.3 * _lit);

        canvas.Save();
        canvas.Translate(Middle, Ground);
        canvas.Scale(Fill * (float)_wide, Fill * (float)_tall);
        canvas.RotateDegrees((float)_shiver);
        canvas.Translate(-Middle, -Foot);
        var image = Fit(images, 0);
        float zoom = image.Width / Side;
        for (int i = 0; i <= Rows; i++)
        {
            float y = Side * i / Rows;
            double high = Math.Max(0, (Foot - y) / Foot);
            float bend = (float)(_sway * Math.Pow(high, 1.6) * (20 * Math.Sin(Math.Tau * _wave - high * 2.4) + 7 * Math.Sin(Math.Tau * 2 * _wave - high * 5)));
            float grow = (float)(1 + _sway * 0.035 * high * Math.Sin(Math.Tau * 2 * _wave + high * 6));
            _places[i * 2] = new(Middle - Middle * grow + bend, y);
            _places[i * 2 + 1] = new(Middle + Middle * grow + bend, y);
            _colors[i * 2] = new(0, y * zoom);
            _colors[i * 2 + 1] = new(Side * zoom, y * zoom);
        }

        using var vertices = SKVertices.CreateCopy(SKVertexMode.TriangleStrip, _places, _colors, null);
        using var paint = new SKPaint { Shader = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, Smooth) };
        if (_lit < 1) paint.ColorFilter = Dim();
        canvas.DrawVertices(vertices, SKBlendMode.Modulate, paint);
        canvas.Restore();

        if (_sway <= 0) return;
        // Tàn lửa bay lên, mỗi tàn một nhịp
        using var ember = new SKPaint { IsAntialias = true };
        for (int i = 0; i < 6; i++)
        {
            double life = (_wave + i * 0.171) % 1;
            float x = Middle + (i - 2.5f) * 48 + 16 * (float)Math.Sin(Math.Tau * (life + i * 0.3)), y = (float)(330 - 270 * life);
            ember.Color = Gold.WithAlpha((byte)(220 * _sway * Math.Sin(Math.PI * life)));
            canvas.DrawCircle(x, y, (float)(6.5 - 4 * life), ember);
        }
    }

    /// <summary>Lửa tắt thì xám, đóng băng thì ngả lam.</summary>
    private SKColorFilter Dim()
    {
        float s = (float)_lit, ice = (float)_ice;
        // Độ sáng cảm nhận của từng kênh, rồi trộn dần về màu gốc theo độ cháy
        const float R = 0.30f, G = 0.59f, B = 0.11f;
        float red = 1 - 0.38f * ice, green = 1 - 0.05f * ice, blue = 1 + 0.3f * ice;
        float k = 1 - s;
        return SKColorFilter.CreateColorMatrix(
        [
            red * (R * k + s), red * G * k, red * B * k, 0, 0,
            green * R * k, green * (G * k + s), green * B * k, 0, 0.02f * ice,
            blue * R * k, blue * G * k, blue * (B * k + s), 0, 0.12f * ice,
            0, 0, 0, 1, 0
        ]);
    }
}
