using System.Text.RegularExpressions;
using VinaFlash.Application.Common;

namespace VinaFlash.Application.Updates;

public enum UpdateLevel { None, Gentle, Recommended, Required }

/// <summary>Điều app nhớ giữa các lần mở để hiện bảng cập nhật ngay, chưa cần đợi mạng.</summary>
public sealed record UpdateMemory
{
    public LatestAppDto? Answer { get; init; }
    /// <summary>Bản đã hỏi gần nhất, số lần đã hỏi và lần hỏi cuối.</summary>
    public string? AskedVersion { get; init; }
    public int AskedCount { get; init; }
    public DateTime? AskedAtUtc { get; init; }
    /// <summary>Phiên bản của lần chạy trước, để biết app vừa được cập nhật.</summary>
    public string? LastRunVersion { get; init; }

    public UpdateMemory Asked(string version, DateTime nowUtc) => this with
    {
        AskedVersion = version,
        AskedCount = AskedVersion == version ? AskedCount + 1 : 1,
        AskedAtUtc = nowUtc
    };
}

/// <summary>Khi nào hỏi cập nhật và khi nào được phép giữ người học lại. Không đụng tới mạng hay giao diện.</summary>
public static class UpdatePolicy
{
    public const int GentleTimes = 3;
    public static readonly TimeSpan GentleEvery = TimeSpan.FromDays(3);
    public static readonly TimeSpan RecommendedEvery = TimeSpan.FromDays(1);

    /// <summary>Có bản mới hơn cho đúng hệ máy này không. Dùng cho chấm nhỏ ở Cài đặt.</summary>
    public static bool HasUpdate(LatestAppDto? answer, string current, string platform) =>
        answer is not null && AppVersion.IsNewer(answer.Version, current) && AppPlatform.HasFileFor(answer, platform);

    /// <param name="fresh">Máy chủ vừa trả lời trong lần mở này. Câu trả lời cũ không bao giờ được khóa app.</param>
    public static UpdateLevel LevelOf(LatestAppDto? answer, string current, string platform, bool fresh)
    {
        if (!HasUpdate(answer, current, platform)) return UpdateLevel.None;
        return answer!.Advice?.Level switch
        {
            "none" => UpdateLevel.None,
            "recommended" => UpdateLevel.Recommended,
            "required" => fresh ? UpdateLevel.Required : UpdateLevel.Recommended,
            _ => UpdateLevel.Gentle // máy chủ cũ không nói gì, hoặc mức mà bản này chưa biết
        };
    }

    public static bool ShouldAsk(UpdateLevel level, UpdateMemory memory, string version, DateTime nowUtc)
    {
        if (level == UpdateLevel.None) return false;
        if (level == UpdateLevel.Required || memory.AskedVersion != version || memory.AskedAtUtc is not { } last) return true;
        // Đồng hồ máy bị lùi thì coi như vừa hỏi, không hỏi dồn
        var since = nowUtc - last;
        return level == UpdateLevel.Recommended ? since >= RecommendedEvery : memory.AskedCount < GentleTimes && since >= GentleEvery;
    }

    /// <summary>Tệp hợp với chip của máy. Chưa có mã kiểm tra hoặc địa chỉ lạ thì trả null và app chỉ mở trang tải.</summary>
    public static AppFileDto? PickFile(LatestAppDto? answer, string platform, bool isArm64, bool allowLocalhost = false)
    {
        var usable = (answer?.Files ?? []).Where(f => IsSha256(f.Sha256) && f.Size > 0 && IsTrusted(f.Url, allowLocalhost)).ToList();
        AppFileDto? Of(string kind) => usable.FirstOrDefault(f => f.Kind == kind);
        return platform switch
        {
            AppPlatform.Android => (isArm64 ? Of(AppFileKind.AndroidArm64) : null) ?? Of(AppFileKind.AndroidUniversal),
            AppPlatform.Windows => Of(AppFileKind.WindowsSetup),
            _ => null
        };
    }

    /// <summary>Chỉ nhận tệp phát hành của chính dự án này.</summary>
    public static bool IsTrusted(string? url, bool allowLocalhost = false) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.UserInfo.Length == 0 &&
        (uri is { Scheme: "https", Host: "github.com", IsDefaultPort: true } && uri.AbsolutePath.StartsWith("/datweb07/VinaFlash/releases/download/", StringComparison.Ordinal)
         || allowLocalhost && uri is { Scheme: "http", Host: "localhost" });

    public static bool IsSha256(string? text) => text is { Length: 64 } && text.All(char.IsAsciiHexDigit);

    private static readonly (string Installer, string Host)[] Stores =
    [
        ("com.android.vending", "play.google.com"), ("com.apkpure.aegon", "apkpure.com"),
        ("com.uptodown", "uptodown.com"), ("com.uptodown.installer", "uptodown.com"),
        ("cm.aptoide.pt", "aptoide.com"), ("com.sec.android.app.samsungapps", "galaxystore.samsung.com")
    ];

    public static bool IsStore(string? installer) => Stores.Any(s => s.Installer == installer);

    /// <summary>Trang của đúng cửa hàng đã cài app, chỉ khi sổ quản trị ghi cửa hàng đó đã có bản này.</summary>
    public static string? StoreLink(LatestAppDto? answer, string? installer)
    {
        string? host = Stores.FirstOrDefault(s => s.Installer == installer).Host;
        if (host is null || answer is null) return null;
        return answer.Stores?.FirstOrDefault(s => Uri.TryCreate(s.Link, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            && (uri.Host == host || uri.Host.EndsWith("." + host, StringComparison.Ordinal))
            && s.Version is not null && !AppVersion.IsNewer(answer.Version, s.Version))?.Link;
    }

    /// <summary>Bảng "Có gì mới" chỉ dành cho người đã dùng bản trước. Bản 1.4.1 chưa ghi lại phiên bản nên nhận ra bằng việc đã học.</summary>
    public static bool JustUpdated(string? lastRun, string current, bool usedBefore) =>
        lastRun is null ? usedBefore : AppVersion.IsNewer(current, lastRun);
}

/// <summary>Rút 2 đến 4 dòng dễ đọc từ ghi chú viết bằng Markdown. Kết quả là chữ thường, không bao giờ được chạy như mã.</summary>
public static partial class UpdateNotes
{
    public const int MaxLines = 4;
    private const int MaxLength = 140;

    public static IReadOnlyList<string> Lines(string? notes)
    {
        var all = (notes ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("```") && !l.StartsWith('|') && !l.StartsWith("---")).ToList();
        var bullets = all.Where(l => Bullet().IsMatch(l)).ToList();
        return (bullets.Count > 0 ? bullets : all.Where(l => !l.StartsWith('#')))
            .Select(Clean).Where(l => l.Length > 0).Take(MaxLines).ToList();
    }

    private static string Clean(string line)
    {
        line = Bullet().Replace(line, "");
        line = Link().Replace(line, "$1");
        line = Address().Replace(Tag().Replace(line, ""), "").Replace("**", "").Replace("`", "").Trim();
        if (line.Length <= MaxLength) return line;
        int cut = line.LastIndexOf(' ', MaxLength);
        return line[..(cut > 0 ? cut : MaxLength)] + "…";
    }

    [GeneratedRegex(@"^([-*+]|\d+[.)])\s+")] private static partial Regex Bullet();
    [GeneratedRegex(@"!?\[([^\]]*)\]\([^)]*\)")] private static partial Regex Link();
    [GeneratedRegex(@"<[^>]*>")] private static partial Regex Tag();
    [GeneratedRegex(@"https?://\S+")] private static partial Regex Address();
}
