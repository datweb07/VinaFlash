using System.Text.Json.Serialization;

namespace VinaFlash.Application.Common;

/// <summary>Bản phát hành mới nhất. DownloadUrl null khi chưa có trang tải.</summary>
/// <param name="Platforms">Nền tảng đã có tệp cài trong bản này (xem <see cref="AppPlatform"/>). Null khi máy chủ còn là bản cũ.</param>
/// <param name="Advice">Chỉ có khi người hỏi nói rõ hệ máy. Bản 1.4.1 trở về trước không hỏi như vậy và bỏ qua trường này.</param>
public sealed record LatestAppDto(string? Version, string? DownloadUrl, IReadOnlyList<string>? Platforms = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AppUpdateAdvice? Advice = null);

/// <summary>Lời nhắc cập nhật dành cho bản app sau 1.4.1.</summary>
/// <param name="Level">none, gentle, recommended hoặc required.</param>
/// <param name="MinimumVersion">Phiên bản thấp nhất còn được dùng, không bao giờ cao hơn bản đang được báo.</param>
public sealed record AppUpdateAdvice(string Level, string? MinimumVersion = null, string? MessageVi = null, string? MessageEn = null,
    string? NotesVi = null, string? NotesEn = null);

/// <summary>Tên nền tảng dùng chung giữa app, máy chủ và trang tải.</summary>
public static class AppPlatform
{
    public const string Android = "android";
    public const string Windows = "windows";
    public const string MacOS = "macos";
    public const string IOS = "ios";
    public const string Linux = "linux";

    /// <summary>Tệp cài này dành cho nền tảng nào. Tệp không phải bản cài (mã kiểm tra, mã nguồn) trả về null.</summary>
    public static string? OfFile(string? name) => Path.GetExtension(name ?? "").ToLowerInvariant() switch
    {
        ".apk" => Android,
        ".exe" => Windows,
        ".dmg" => MacOS,
        ".ipa" => IOS,
        ".appimage" => Linux,
        _ => null
    };

    public static IReadOnlyList<string> OfFiles(IEnumerable<string?> names) => names.Select(OfFile).OfType<string>().Distinct().ToList();

    /// <summary>
    /// Bản mới có tệp cho máy này không. Máy chủ cũ không nói gì thì chỉ Android và Windows được báo,
    /// vì trước khi có danh sách này mọi bản phát hành đều có đủ hai nền tảng đó.
    /// </summary>
    public static bool HasFileFor(LatestAppDto latest, string platform) => latest.Platforms?.Contains(platform) ?? platform is Android or Windows;
}

public static class AppVersion
{
    /// <summary>"v1.10.0" mới hơn "1.9.3". Chuỗi không đọc được thì coi như không mới hơn.</summary>
    public static bool IsNewer(string? candidate, string? current) =>
        Read(candidate) is { } a && Read(current) is { } b && a > b;

    public static bool IsValid(string? text) => Read(text) is not null;

    private static Version? Read(string? text)
    {
        var parts = (text ?? "").Trim().TrimStart('v', 'V').Split('.');
        if (parts.Length is < 1 or > 4) return null;
        var numbers = new int[4];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out numbers[i])) return null;
        }
        return new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
    }
}
