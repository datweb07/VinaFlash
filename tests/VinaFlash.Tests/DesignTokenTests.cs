using System.Text.Json;
using System.Text.RegularExpressions;

namespace VinaFlash.Tests;

/// <summary>
/// Giữ hệ thống thiết kế không bị xói mòn: mã màu, cỡ chữ, bo góc phải lấy từ design/tokens.json và chỉ lớp Motion
/// được gọi API hoạt họa. Những chỗ cũ chưa chuyển nằm trong design-token-baseline.json: con số chỉ được giảm.
/// </summary>
public sealed class DesignTokenTests
{
    private static readonly double[] FontSizes = [28, 22, 17, 16, 13];
    private static readonly double[] Radii = [8, 12, 16, 24, 999];

    /// <summary>File vẽ tranh được phép có bảng màu riêng.</summary>
    private static readonly (string File, string Reason)[] Paintings =
    [
        ("Components/FestivalScene.cs", "tranh cảnh lễ hội"),
        ("Components/Avatar/AvatarCanvasDrawable.cs", "tranh nhân vật"),
        ("Components/Cast/CastArt.cs", "tranh ba bạn đồng hành"),
        ("Components/Bong/BongArt.cs", "tranh robot Bông"),
        ("Components/Energy/JarArt.cs", "tranh bình năng lượng"),
        ("Components/Rewards/CelebrationCanvasDrawable.cs", "màu pháo giấy, dùng chung cho mọi màn ăn mừng"),
        ("Components/Rewards/SparkBurst.cs", "màu tia lửa và tia sáng, phải sáng hơn màu giao diện")
    ];

    private static readonly Regex AnimationApi = new(
        @"\b(ScaleToAsync|TranslateToAsync|FadeToAsync|RotateToAsync|Rotate[XY]ToAsync|RelScaleToAsync|RelRotateToAsync|LayoutToAsync|AbortAnimation|CancelAnimations|new\s+Animation\b)");

    private static string Mobile => Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Mobile");

    private static IEnumerable<(string File, string Text)> Sources() =>
        new[] { "Views", "Components" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(Mobile, folder), "*.*", SearchOption.AllDirectories))
            .Where(path => path.EndsWith(".cs") || path.EndsWith(".xaml"))
            .Select(path => (Path.GetRelativePath(Mobile, path).Replace('\\', '/'), File.ReadAllText(path)))
            .Where(source => !source.Item1.StartsWith("Views/DevTools/"));

    private static Dictionary<string, int> Violations()
    {
        var found = new Dictionary<string, int>();
        foreach (var (file, text) in Sources())
        {
            int colors = Paintings.Any(p => file.EndsWith(p.File)) ? 0 : Regex.Matches(text, "\"#[0-9A-Fa-f]{3,8}\"").Count;
            int fonts = Off(text, @"FontSize\s*=\s*""?([\d.]+)", FontSizes);
            int radii = Off(text, @"(?:RoundRectangle\s+|CornerRadius\s*=\s*""?)([\d.]+)", Radii);
            if (colors + fonts + radii > 0) found[file] = colors + fonts + radii;
        }

        return found;

        static int Off(string text, string pattern, double[] allowed) => Regex.Matches(text, pattern)
            .Count(m => !allowed.Contains(double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void Screens_UseTokens_AndOldViolationsOnlyShrink()
    {
        var path = Path.Combine(EffectsTests.RepoRoot(), "tests", "VinaFlash.Tests", "design-token-baseline.json");
        var now = Violations();
        if (Environment.GetEnvironmentVariable("VF_UPDATE_BASELINE") == "1")
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new SortedDictionary<string, int>(now, StringComparer.Ordinal), new JsonSerializerOptions { WriteIndented = true }) + "\n");
        }

        var baseline = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(path))!;
        var worse = now.Where(v => v.Value > baseline.GetValueOrDefault(v.Key)).Select(v => $"{v.Key}: {baseline.GetValueOrDefault(v.Key)} → {v.Value}");
        Assert.True(!worse.Any(), "Có mã màu, cỡ chữ hoặc bo góc ngoài design/tokens.json:\n" + string.Join('\n', worse));

        var better = baseline.Where(b => now.GetValueOrDefault(b.Key) < b.Value).Select(b => $"{b.Key}: {b.Value} → {now.GetValueOrDefault(b.Key)}");
        Assert.True(!better.Any(), "Đã sửa bớt, hãy hạ mốc bằng cách chạy test với VF_UPDATE_BASELINE=1:\n" + string.Join('\n', better));
    }

    [Fact]
    public void OnlyMotion_CallsAnimationApi()
    {
        var calls = Sources().Where(s => !s.File.StartsWith("Components/Motion/") && AnimationApi.IsMatch(s.Text)).Select(s => s.File);
        Assert.Empty(calls);
    }

    [Fact]
    public void ThemeChanges_AreSubscribedInOnePlace()
    {
        // Đăng ký thẳng vào Application giữ trang đã đóng trong bộ nhớ mãi mãi
        var leaks = Sources().Where(s => s.File != "Components/DesignTheme.cs" && s.Text.Contains("RequestedThemeChanged")).Select(s => s.File);
        Assert.Empty(leaks);
    }

    [Fact]
    public void ColorKeys_InCode_ExistInTokens()
    {
        var keys = Regex.Matches(File.ReadAllText(Path.Combine(Mobile, "Resources", "Styles", "Colors.xaml")), "x:Key=\"(\\w+)\"")
            .Select(m => m.Groups[1].Value).ToHashSet();
        var missing = new List<string>();
        foreach (var (file, text) in Sources())
        {
            foreach (Match m in Regex.Matches(text, "ThemeTokenHelper\\.Themed\\(\"(\\w+)\"\\)"))
            {
                if (!keys.Contains(m.Groups[1].Value + "Light") || !keys.Contains(m.Groups[1].Value + "Dark")) missing.Add($"{file}: {m.Groups[1].Value}");
            }

            foreach (Match m in Regex.Matches(text, "ThemeTokenHelper\\.Get\\(\"(\\w+)\"\\)"))
            {
                if (!keys.Contains(m.Groups[1].Value)) missing.Add($"{file}: {m.Groups[1].Value}");
            }
        }

        Assert.Empty(missing);
    }

    [Fact]
    public void Animations_StayWithinBudget()
    {
        foreach (var path in Directory.GetFiles(Path.Combine(Mobile, "Resources", "Raw", "anim"), "*.json"))
        {
            string name = Path.GetFileName(path);
            Assert.True(new FileInfo(path).Length <= 60 * 1024, $"{name} nặng hơn 60KB");
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            double fps = doc.RootElement.GetProperty("fr").GetDouble();
            foreach (var marker in doc.RootElement.GetProperty("markers").EnumerateArray())
            {
                string segment = marker.GetProperty("cm").GetString()!;
                double seconds = marker.GetProperty("dr").GetDouble() / fps;
                Assert.True(segment.StartsWith("idle") || segment.EndsWith("loop") || seconds <= 2.5, $"{name}/{segment} dài {seconds:0.0}s");
            }
        }
    }
}
