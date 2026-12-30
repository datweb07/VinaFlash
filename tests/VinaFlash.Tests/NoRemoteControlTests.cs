using System.Text.RegularExpressions;

namespace VinaFlash.Tests;

/// <summary>App của người học không được mang theo công cụ điều khiển từ ngoài, cũng không được mở cổng nghe.</summary>
public class NoRemoteControlTests
{
    private static string Mobile => Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Mobile");

    private static IEnumerable<string> Files(string pattern) => Directory.EnumerateFiles(Mobile, pattern, SearchOption.AllDirectories)
        .Where(p => !Regex.IsMatch(p, @"[\\/](bin|obj)[\\/]"));

    [Fact]
    public void Project_ReferencesNoAutomationAgent() =>
        Assert.DoesNotContain(Files("*.csproj"), p => Regex.IsMatch(File.ReadAllText(p), "DevFlow|Appium|Automation\\.Agent", RegexOptions.IgnoreCase));

    [Fact]
    public void App_OpensNoListeningPort() =>
        Assert.DoesNotContain(Files("*.cs"), p => Regex.IsMatch(File.ReadAllText(p), @"\b(HttpListener|TcpListener|KestrelServer)\b"));

    /// <summary>Trang thử và hình để so chỉ vào bản phòng thử.</summary>
    [Fact]
    public void LabPictures_NeverShipInRelease() =>
        Assert.Matches("""Resources\\Clay[^>]*Condition="'\$\(VfLab\)' == 'true' Or '\$\(Configuration\)' == 'Debug'""", File.ReadAllText(Files("VinaFlash.Mobile.csproj").Single()));
}
