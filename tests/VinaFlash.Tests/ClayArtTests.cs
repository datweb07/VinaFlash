using System.Globalization;
using System.Text.RegularExpressions;
using VinaFlash.Application.Effects;

namespace VinaFlash.Tests;

/// <summary>Hình 3D: rương giữ đủ trạng thái và nhịp của rương phẳng, ảnh đủ và nhẹ, chỉ xuất hiện ở bốn màn đã duyệt.</summary>
public class ClayArtTests
{
    private static string Repo(params string[] path) => Path.Combine([EffectsTests.RepoRoot(), .. path]);

    private static string Art => Repo("src", "VinaFlash.Mobile", "Resources", "Raw", "clay");

    [Theory]
    [InlineData("idle_ready")]
    [InlineData("anticipate")]
    [InlineData("shake_loop")]
    [InlineData("open")]
    [InlineData("idle_open")]
    [InlineData("refuse")]
    public void EverySegment_LastsAsLongAsTheFlatChest(string segment)
    {
        using var flat = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Repo("src", "VinaFlash.Mobile", "Resources", "Raw", "anim", "chest.json")));
        double frames = flat.RootElement.GetProperty("markers").EnumerateArray().Single(m => m.GetProperty("cm").GetString() == segment).GetProperty("dr").GetDouble();
        Assert.Equal(frames / 60 * 1000, ClayChestMotion.Milliseconds(segment), 3);
    }

    /// <summary>Đoạn sau bắt đầu đúng chỗ đoạn trước dừng, nên nối vào nhau không giật.</summary>
    [Theory]
    [InlineData("anticipate", "shake_loop")]
    [InlineData("anticipate", "open")]
    [InlineData("anticipate", "refuse")]
    [InlineData("shake_loop", "shake_loop")]
    [InlineData("open", "idle_open")]
    [InlineData("idle_open", "idle_open")]
    [InlineData("refuse", "idle_ready")]
    [InlineData("idle_ready", "idle_ready")]
    public void Segments_JoinWithoutAJump(string from, string to)
    {
        var (end, start) = (ClayChestMotion.At(from, 1), ClayChestMotion.At(to, 0));
        Assert.Equal(ClayChestMotion.FrameFor(end.Lid), ClayChestMotion.FrameFor(start.Lid));
        Assert.Equal(end.Turn, start.Turn, 2);
        Assert.Equal(end.ScaleX, start.ScaleX, 2);
        Assert.Equal(end.ScaleY, start.ScaleY, 2);
        Assert.Equal(end.Glow, start.Glow, 2);
    }

    /// <summary>Nắp chỉ bật khi máy chủ đã xác nhận; mất mạng thì đóng lại.</summary>
    [Fact]
    public void TheLid_OpensOnlyInTheOpenSegment_AndShutsWhenRefused()
    {
        foreach (string segment in new[] { "idle_ready", "anticipate", "shake_loop", "refuse" })
        {
            for (int i = 0; i <= 100; i++) Assert.InRange(ClayChestMotion.At(segment, i / 100.0).Lid, 0, 7);
        }

        Assert.Equal(0, ClayChestMotion.At("refuse", 1).Lid);
        Assert.InRange(ClayChestMotion.At("open", 140 / 700.0).Lid, 45, 90); // đúng lúc có tiếng và rung
        Assert.InRange(ClayChestMotion.At("open", 1).Lid, 70, 76);
    }

    [Fact]
    public void ThePictures_MatchTheRenderScript_AndAreAllThere()
    {
        string script = File.ReadAllText(Repo("tools", "3d", "build.py"));
        var lid = Regex.Match(script, @"^LID = \[(.+)\]", RegexOptions.Multiline).Groups[1].Value.Split(',').Select(v => double.Parse(v, CultureInfo.InvariantCulture));
        Assert.Equal(ClayChestMotion.LidFrames, lid);

        var wanted = ClayChestMotion.Woods.Values.SelectMany(w => Enumerable.Range(0, ClayChestMotion.LidFrames.Count).Select(i => $"chest-{w}-{i:00}"))
            .Concat(["cup-bronze", "cup-silver", "cup-gold", "cup-platinum", "cup-diamond", "gem", "flame"]).Order();
        Assert.Equal(wanted, Directory.GetFiles(Art).Select(f => Path.GetFileNameWithoutExtension(f)).Order());
    }

    [Fact]
    public void ThePictures_StayUnderTwoMegabytes() => Assert.InRange(Directory.GetFiles(Art).Sum(f => new FileInfo(f).Length), 1, 2 * 1024 * 1024);

    /// <summary>Đổi về hình phẳng ở đúng một chỗ: không trang nào tự dựng hình 3D.</summary>
    [Fact]
    public void OnlyBigArt_CreatesClay()
    {
        var makers = Directory.EnumerateFiles(Repo("src", "VinaFlash.Mobile"), "*.cs", SearchOption.AllDirectories)
            .Where(p => !Regex.IsMatch(p, @"[\\/](bin|obj|DevTools)[\\/]") && Regex.IsMatch(File.ReadAllText(p), @"new Clay\w+\("));
        Assert.Equal(["ClayView.cs"], makers.Select(Path.GetFileName));
    }
}
