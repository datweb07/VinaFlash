using System.Text.Json.Serialization;

namespace VinaFlash.Application.Common;

/// <summary>Bản phát hành mới nhất. DownloadUrl null khi chưa có trang tải.</summary>
/// <param name="Platforms">Nền tảng đã có tệp cài trong bản này (xem <see cref="AppPlatform"/>). Null khi máy chủ còn là bản cũ.</param>
/// <param name="Advice">Chỉ có khi người hỏi nói rõ hệ máy. Bản 1.4.1 trở về trước không hỏi như vậy và bỏ qua trường này.</param>
/// <param name="Files">Tệp cài của hệ máy đang hỏi, để app 1.5.0 trở đi tự tải và tự kiểm.</param>
/// <param name="Stores">Cửa hàng đang mở của hệ máy đang hỏi, theo sổ người quản trị ghi.</param>
public sealed record LatestAppDto(string? Version, string? DownloadUrl, IReadOnlyList<string>? Platforms = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AppUpdateAdvice? Advice = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AppFileDto>? Files = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AppStoreDto>? Stores = null);

/// <param name="Kind">Một trong <see cref="AppFileKind"/>.</param>
/// <param name="Sha256">Null khi GitHub chưa tính: app không được tự cài tệp này.</param>
public sealed record AppFileDto(string Kind, string Url, long Size, string? Sha256);

/// <param name="Version">Bản cửa hàng đang phát, null khi người quản trị chưa ghi.</param>
public sealed record AppStoreDto(string Name, string Link, string? Version);

public static class AppFileKind
{
    public const string AndroidArm64 = "android-arm64";
    public const string AndroidUniversal = "android-universal";
    public const string WindowsSetup = "windows-setup";

    /// <summary>Đọc theo tên tệp mà release-clients.yml đặt. Tệp app không tự cài được thì null.</summary>
    public static string? Of(string? name) => AppPlatform.OfFile(name) switch
    {
        AppPlatform.Android when name!.Contains("arm64", StringComparison.OrdinalIgnoreCase) => AndroidArm64,
        AppPlatform.Android when name!.Contains("universal", StringComparison.OrdinalIgnoreCase) => AndroidUniversal,
        AppPlatform.Windows when name!.Contains("Setup", StringComparison.OrdinalIgnoreCase) => WindowsSetup,
        _ => null
    };
}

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

    /// <summary>Số phiên bản người dùng thấy, ba phần. Windows trả về bốn phần: "1.6.0.0" ở bản Store, "1.6.0.1" ở bản EXE.</summary>
    public static string Short(string text) => Read(text) is { } v ? v.ToString(3) : text;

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
