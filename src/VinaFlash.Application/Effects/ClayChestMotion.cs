namespace VinaFlash.Application.Effects;

/// <summary>Dáng của rương 3D ở một thời điểm. Góc tính bằng độ, <paramref name="Glow"/> từ 0 tới 1.</summary>
public readonly record struct ChestPose(double Lid, double ScaleX, double ScaleY, double Turn, double Glow);

/// <summary>
/// Chuyển động của rương 3D: cùng tên đoạn, cùng độ dài và cùng nhịp với rương phẳng (tools/animation/motions/chest.py),
/// nên tiếng, rung và tia lửa của màn mở rương không phải chỉnh lại. Mốc ghi theo khung hình, 60 khung một giây.
/// </summary>
public static class ClayChestMotion
{
    /// <summary>Góc mở nắp của từng ảnh đã kết xuất, khớp với LID trong tools/3d/build.py.</summary>
    public static readonly IReadOnlyList<double> LidFrames = [0, 1.5, 3, 4.5, 6, 12, 21, 32, 44, 56, 65, 70, 73, 76, 80, 85];

    /// <summary>Loại rương và tên bộ ảnh của nó.</summary>
    public static readonly IReadOnlyDictionary<string, string> Woods = new Dictionary<string, string> { [""] = "gold", ["quest"] = "quest", ["event"] = "event" };

    /// <summary>Nắp mở hẳn khi dừng.</summary>
    private const double Open = 73;

    private static readonly Dictionary<string, (double Frames, Func<double, ChestPose> At)> Segments = new()
    {
        // Thở nhẹ, giữa chừng nắp hé hai nhịp cho ánh sáng lọt ra
        ["idle_ready"] = (150, f => new(
            Keyframes.At(f, (70, 0), (78, 6), (87, 2), (95, 4.5), (106, 0)),
            Keyframes.At(f, (0, 1), (38, 1.016), (76, 0.992), (104, 1.01), (150, 1)),
            Keyframes.At(f, (0, 1), (38, 0.976), (76, 1.018), (104, 0.988), (150, 1)),
            0,
            Keyframes.At(f, (69, 0), (79, 1), (88, 0.5), (96, 0.85), (107, 0)))),
        ["anticipate"] = (21, f => new(
            Keyframes.At(f, (9, 0), (13, 3), (16, 0.5), (19, 3.5), (21, 1.5)),
            Keyframes.At(f, (0, 1), (6, 1.09), (12, 0.96), (21, 1.015)),
            Keyframes.At(f, (0, 1), (6, 0.85), (12, 1.05), (21, 0.98)),
            Keyframes.At(f, (8, 0), (12, -3), (16, 4.2), (19, -5), (21, 5.5)),
            Keyframes.At(f, (10, 0), (21, 0.6)))),
        // Lắc khi còn chờ máy chủ: đầu và cuối trùng nhau để lặp không giật
        ["shake_loop"] = (24, f => new(
            Keyframes.At(f, (0, 1.5), (4, 4.5), (8, 0.8), (12, 4.5), (16, 0.8), (20, 4.5), (24, 1.5)),
            Keyframes.At(f, (0, 1.015), (6, 0.985), (12, 1.015), (18, 0.985), (24, 1.015)),
            Keyframes.At(f, (0, 0.98), (6, 1.02), (12, 0.98), (18, 1.02), (24, 0.98)),
            Keyframes.At(f, (0, 5.5), (4, -5.5), (8, 5.5), (12, -5.5), (16, 5.5), (20, -5.5), (24, 5.5)),
            Keyframes.At(f, (0, 0.6), (6, 0.95), (12, 0.6), (18, 0.95), (24, 0.6)))),
        // Nắp bật ra sau, vượt đà rồi dừng. Bật ở khung 8 (140 ms): tiếng, rung và tia lửa bám vào đây
        ["open"] = (42, f => new(
            Keyframes.At(f, (0, 1.5), (4, 0), (10, Open), (16, 85), (23, 67), (31, 76), (40, Open)),
            Keyframes.At(f, (0, 1.015), (4, 1.12), (11, 0.92), (19, 1.04), (28, 0.988), (38, 1)),
            Keyframes.At(f, (0, 0.98), (4, 0.82), (11, 1.11), (19, 0.96), (28, 1.014), (38, 1)),
            Keyframes.At(f, (0, 5.5), (4, 0)),
            Keyframes.At(f, (0, 0.6), (5, 0.6), (13, 1), (30, 0.72)))),
        ["idle_open"] = (150, f => new(Open, Keyframes.At(f, (0, 1), (75, 1.008), (150, 1)), Keyframes.At(f, (0, 1), (75, 0.989), (150, 1)), 0,
            Keyframes.At(f, (0, 0.72), (75, 0.92), (150, 0.72)))),
        // Chưa mở được: nắp sập lại, lắc đầu hai nhịp chậm rồi ngồi yên
        ["refuse"] = (42, f => new(
            Keyframes.At(f, (0, 1.5), (5, 0)),
            Keyframes.At(f, (0, 1.015), (8, 1.04), (18, 0.99), (30, 1)),
            Keyframes.At(f, (0, 0.98), (8, 0.93), (18, 1.015), (30, 1)),
            Keyframes.At(f, (0, 5.5), (6, -4), (14, 3), (22, -1.8), (30, 0)),
            Keyframes.At(f, (0, 0.6), (10, 0))))
    };

    public static IEnumerable<string> Names => Segments.Keys;

    /// <summary>Độ dài một đoạn, 0 nếu không có đoạn đó.</summary>
    public static double Milliseconds(string segment) => Segments.TryGetValue(segment, out var s) ? s.Frames / 60 * 1000 : 0;

    public static ChestPose At(string segment, double t) => Segments[segment].At(Math.Clamp(t, 0, 1) * Segments[segment].Frames);

    /// <summary>Ảnh gần góc nắp đang cần nhất.</summary>
    public static int FrameFor(double lid)
    {
        int best = 0;
        for (int i = 1; i < LidFrames.Count; i++)
        {
            if (Math.Abs(LidFrames[i] - lid) < Math.Abs(LidFrames[best] - lid)) best = i;
        }

        return best;
    }
}
