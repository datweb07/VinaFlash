using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using VinaFlash.Application.Common;
using Xunit;

namespace VinaFlash.Tests;

/// <summary>
/// Quét chữ người dùng đọc được: AppStrings.resx, XAML, chuỗi trong mã C# và dữ liệu seed.
/// Từ cấm theo bảng 7.2 của tài liệu yêu cầu.
/// </summary>
public class UserFacingCopyTests
{
    private static readonly Regex Banned = new(
        @"\b(streak( freeze)?|friends quest|quest|feed|league|username|shadowing|placement test|kiểm tra thích ứng|radar|SM-2|" +
        @"offline|ngoại tuyến|widget|reduce motion|WCAG|IPA|JSON|feature flag|debug|FPS|STT|HTTP|token|máy chủ|cổng tuổi|thử nghiệm)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Emoji và ký hiệu hình vẽ; viết bằng mã để chính tệp này không chứa hình nào
    private static readonly Regex Emoji = new(@"[\uD83C-\uD83E][\uDC00-\uDFFF]|[\u2300-\u23FF\u2600-\u27BF\u2B00-\u2BFF\uFE0F]");

    /// <summary>Ngoại lệ từ cấm: (đường dẫn, nguyên văn) kèm lý do. Thêm mục mới phải ghi rõ vì sao.</summary>
    private static readonly (string File, string Text, string Reason)[] Exceptions =
    [
        ("AppStrings.resx", "Thử nghiệm", "Nhãn ở phần luyện nói Windows, chủ dự án yêu cầu giữ tới khi có người Việt thật thử đủ")
    ];

    /// <summary>Tệp không chứa chữ cho người học.</summary>
    private static readonly (string Path, string Reason)[] SkippedFiles =
    [
        ("Persistence/Migrations/", "mã do EF sinh"),
        ("Seed/AdminCliSeeder.cs", "thông báo dòng lệnh cho người vận hành"),
        ("VinaFlash.Api/Program.cs", "mô tả Swagger cho lập trình viên"),
        ("Views/DevTools/", "trang thử hiệu ứng cho lập trình viên, không có lối vào trong app"),
        ("Common/UserMessageMapper.cs", "chứa mẫu nhận diện thuật ngữ kỹ thuật"),
        ("Compliance/PrivacyAndModerationPolicy.cs:ProfanityTokens", "danh sách từ bị chặn")
    ];

    private static string Root
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VinaFlash.sln")) && !Directory.Exists(Path.Combine(dir.FullName, "src")))
                dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("Không tìm thấy thư mục gốc dự án.");
        }
    }

    private static IEnumerable<(string File, string Text)> Copy()
    {
        var src = Path.Combine(Root, "src");
        foreach (var path in Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(src, path).Replace('\\', '/');
            if (rel.Contains("/bin/") || rel.Contains("/obj/") || SkippedFiles.Any(x => rel.EndsWith(x.Path) || rel.Contains(x.Path)))
                continue;

            IEnumerable<string> texts = Path.GetExtension(path) switch
            {
                ".resx" => XDocument.Load(path).Root!.Elements("data").Select(d => d.Element("value")?.Value ?? ""),
                ".xaml" when rel.Contains("Mobile/") => XamlTexts(path),
                ".xml" when rel.Contains("Platforms/Android/") => XDocument.Load(path).Descendants().Attributes()
                    .Where(a => a.Name.LocalName is "text" or "label" or "description" or "contentDescription").Select(a => a.Value),
                ".cs" => CSharpLiterals(File.ReadAllText(path)).Where(IsProse),
                ".json" when rel.Contains("/Seed/") => JsonTexts(path),
                _ => []
            };

            foreach (var text in texts) yield return (rel, text);
        }
    }

    private static IEnumerable<string> XamlTexts(string path) =>
        XDocument.Load(path).Descendants()
            .SelectMany(e => e.Attributes())
            .Where(a => a.Name.LocalName is "Text" or "Title" or "Placeholder" or "Description" or "Header"
                or "Subtitle" or "Message" or "Hint" or "Label" or "Caption" || a.Name.LocalName.EndsWith("Description"))
            .Select(a => a.Value)
            .Select(v => Regex.Replace(v, @"\{[^}]*\}", " "));

    private static IEnumerable<string> JsonTexts(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var result = new List<string>();
        Walk(doc.RootElement);
        return result;

        void Walk(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Object) foreach (var p in e.EnumerateObject()) Walk(p.Value);
            else if (e.ValueKind == JsonValueKind.Array) foreach (var i in e.EnumerateArray()) Walk(i);
            else if (e.ValueKind == JsonValueKind.String) result.Add(e.GetString()!);
        }
    }

    /// <summary>Câu cho người đọc có dấu tiếng Việt, khoảng trắng hoặc hình vẽ; khóa, đường dẫn và mã thì không.</summary>
    private static bool IsProse(string s) =>
        !s.Contains("://") && !s.StartsWith('/') && (s.Any(c => c > 127) || (s.Trim().Contains(' ') && !Regex.IsMatch(s, @"[=;<>{}]|\b(SELECT|Bearer)\b")));

    /// <summary>Lấy chuỗi trong mã C#, bỏ chú thích, phần nội suy và dòng ghi nhật ký.</summary>
    private static IEnumerable<string> CSharpLiterals(string code)
    {
        code = Regex.Replace(code, @"^.*\b(Debug|Trace|Console)\.Write.*$|^.*_?[Ll]ogger\.Log.*$|^\s*\[GeneratedRegex.*$", "", RegexOptions.Multiline);
        var token = new Regex(
            "//[^\n]*|/\\*[\\s\\S]*?\\*/|'(?:\\\\.|[^'\\\\])+'|\"\"\"(?<raw>[\\s\\S]*?)\"\"\"|" +
            "(?:\\$@|@\\$|@)\"(?<verb>(?:\"\"|[^\"])*)\"|\\$?\"(?<str>(?:\\\\.|\\{(?:[^{}\"]|\"[^\"]*\")*\\}|[^\"\\\\\n])*)\"");
        foreach (Match m in token.Matches(code))
        {
            var group = m.Groups["str"].Success ? m.Groups["str"] : m.Groups["verb"].Success ? m.Groups["verb"] : m.Groups["raw"];
            if (!group.Success) continue;
            var text = m.Value.StartsWith('$') ? Regex.Replace(group.Value, @"\{(?:[^{}""]|""[^""]*"")*\}", "0") : group.Value;
            if (text.Length > 0) yield return text;
        }
    }

    private static void AssertClean(Regex pattern)
    {
        var report = Report(pattern);
        Assert.True(report.Length == 0, "\n" + report);
    }

    private static string Report(Regex pattern)
    {
        var found = new StringBuilder();
        foreach (var (file, text) in Copy())
        {
            var hit = pattern.Match(text);
            if (hit.Success && !Exceptions.Any(x => file.EndsWith(x.File) && text == x.Text))
                found.AppendLine($"{file} [{hit.Value}] {text.Replace('\n', ' ')}");
        }

        return found.ToString();
    }

    [Fact]
    public void Scanner_ReadsEverySource()
    {
        var files = Copy().Select(x => x.File).Distinct().ToList();
        foreach (var suffix in new[] { ".resx", ".xaml", ".cs", ".json" })
            Assert.Contains(files, f => f.EndsWith(suffix));
    }

    [Fact]
    public void Copy_HasNoBannedTerms() => AssertClean(Banned);

    [Fact]
    public void Source_HasNoEmoji()
    {
        var found = new[] { "src", "tests", Path.Combine("web", "admin", "src") }
            .SelectMany(d => Directory.EnumerateFiles(Path.Combine(Root, d), "*.*", SearchOption.AllDirectories))
            .Select(p => p.Replace('\\', '/'))
            .Where(p => !p.Contains("/bin/") && !p.Contains("/obj/") && !p.Contains("/Migrations/")
                && Regex.IsMatch(p, @"\.(cs|xaml|resx|json|xml|svg|ts|tsx|css)$"))
            .SelectMany(p => File.ReadLines(p).Select((line, i) => (p, line, i)))
            .Where(x => Emoji.IsMatch(x.line))
            .Select(x => $"{x.p}:{x.i + 1}");
        Assert.Empty(found);
    }

    [Fact]
    public void Mobile_NeverShowsExceptionMessages()
    {
        var mobile = Path.Combine(Root, "src", "VinaFlash.Mobile");
        var bad = Directory.EnumerateFiles(mobile, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(p => File.ReadLines(p).Select((line, i) => (p, line, i)))
            .Where(x => Regex.IsMatch(x.line, @"\b(ex|e|exception)\.Message\b") && !x.line.Contains("Debug.Write"))
            .Select(x => $"{Path.GetFileName(x.p)}:{x.i + 1}");
        Assert.Empty(bad);
    }

    [Fact]
    public void Mobile_TextLivesInResources()
    {
        var mobile = Path.Combine(Root, "src", "VinaFlash.Mobile");
        var vietnamese = new Regex("\"[^\"]*[\u00C0-\u1EF9][^\"]*\"");
        var found = Directory.EnumerateFiles(mobile, "*.*", SearchOption.AllDirectories)
            .Select(p => p.Replace('\\', '/'))
            .Where(p => (p.EndsWith(".cs") || p.EndsWith(".xaml")) && !p.Contains("/bin/") && !p.Contains("/obj/")
                && !p.Contains("/Views/DevTools/") && !p.Contains("/Resources/"))
            .SelectMany(p => File.ReadLines(p).Select((line, i) => (p, line: Regex.Replace(line, @"//.*$|<!--.*?-->", ""), i)))
            // Thuộc tính [..] bắt buộc là hằng số nên không lấy được từ resx
            .Where(x => vietnamese.IsMatch(x.line) && !Regex.IsMatch(x.line, @"Debug\.|Trace\.|^\s*\["))
            .Select(x => $"{Path.GetFileName(x.p)}:{x.i + 1}");
        Assert.Empty(found);
    }

    /// <summary>Nút tối đa 3 từ, tiêu đề hộp thoại và trang tối đa 5 từ.</summary>
    [Fact]
    public void Buttons_AndTitles_AreShort()
    {
        var mobile = Path.Combine(Root, "src", "VinaFlash.Mobile");
        var values = XDocument.Load(Path.Combine(mobile, "Resources", "Strings", "AppStrings.resx")).Root!.Elements("data")
            .ToDictionary(d => d.Attribute("name")!.Value, d => d.Element("value")!.Value);
        var sources = Directory.EnumerateFiles(mobile, "*.*", SearchOption.AllDirectories)
            .Where(p => (p.EndsWith(".cs") || p.EndsWith(".xaml")) && !p.Replace('\\', '/').Contains("/obj/"))
            .Select(File.ReadAllText).ToList();

        const string key = @"(?:string\.Format\(\s*)?AppStrings\.(\w+)";
        var buttons = new Regex($@"\b(?:Action|LinkButton)\(\s*{key}|(?:Button\b[^<>{{}};]*?\bText=""\{{x:Static strings:|Button\s*\{{[^{{}}]*?\bText\s*=\s*){key}");
        var titles = new Regex($@"(?:\bTitle=""\{{x:Static strings:|\bTitle\s*=\s*|:\s*base\(\s*|(?:AlertAsync|ConfirmAsync|PromptAsync|ChooseAsync)\(\s*){key}");

        var found = new List<string>();
        foreach (var (pattern, limit) in new[] { (buttons, 3), (titles, 5) })
        foreach (var match in sources.SelectMany(s => pattern.Matches(s)))
        {
            var name = match.Groups.Values.Skip(1).First(g => g.Success).Value;
            int words = Regex.Replace(values[name], @"\{[^}]*\}", "0").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Count(w => w.Any(char.IsLetterOrDigit));
            if (name == "GoogleTiepTuc") continue; // Google quy định nguyên văn chữ trên nút này
            if (words > limit) found.Add($"{name}: {values[name]}");
        }

        Assert.Empty(found.Distinct());
    }

    [Theory]
    [InlineData("NETWORK_ERROR", "Không kết nối được (https://x): refused", UserMessageMapper.Offline)]
    [InlineData("HTTP_503", "AI Gia sư đang tạm dừng.", "AI Gia sư đang tạm dừng.")]
    [InlineData("HTTP_503", "<html>Service Unavailable</html>", UserMessageMapper.Trouble)]
    [InlineData("HTTP_500", "Lỗi HTTP 500 (Internal Server Error).", UserMessageMapper.Trouble)]
    [InlineData("HTTP_400", "One or more validation errors occurred.", "Chưa lưu được.")]
    [InlineData("SESSION_EXPIRED", "x", UserMessageMapper.SignInAgain)]
    [InlineData("HTTP_429", null, UserMessageMapper.TooMany)]
    [InlineData("HTTP_400", "Bạn không đủ xu.", "Bạn không đủ xu.")]
    public void Mapper_HidesTechnicalDetail(string code, string? message, string expected) =>
        Assert.Equal(expected, UserMessageMapper.For(code, message, "Chưa lưu được."));
}
