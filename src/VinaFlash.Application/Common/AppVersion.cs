namespace VinaFlash.Application.Common;

/// <summary>Bản phát hành mới nhất. DownloadUrl null khi chưa có trang tải.</summary>
public sealed record LatestAppDto(string? Version, string? DownloadUrl);

public static class AppVersion
{
    /// <summary>"v1.10.0" mới hơn "1.9.3". Chuỗi không đọc được thì coi như không mới hơn.</summary>
    public static bool IsNewer(string? candidate, string? current) =>
        Read(candidate) is { } a && Read(current) is { } b && a > b;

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
