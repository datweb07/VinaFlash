namespace VinaFlash.Application.Common;

/// <summary>
/// Liên kết mở app: <c>vinaflash://invite?code=...</c> và <c>vinaflash://payment?order=...</c>.
/// Liên kết chỉ mở màn hình, không tự làm việc gì thay người dùng. Liên kết lạ bị bỏ qua.
/// </summary>
public static class AppLink
{
    public const string Scheme = "vinaflash";

    /// <summary>Đường dẫn trong app, hoặc null nếu không nhận ra liên kết.</summary>
    public static string? RouteOf(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var link) || link.Scheme != Scheme) return null;
        return link.Host switch
        {
            "invite" when Value(link, "code") is { Length: > 0 } code => $"friends?code={Uri.EscapeDataString(code)}",
            "payment" when Guid.TryParse(Value(link, "order"), out var order) => $"payment?order={order:N}",
            _ => null
        };
    }

    private static string? Value(Uri link, string name)
    {
        foreach (string pair in link.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = pair.Split('=', 2);
            if (parts.Length == 2 && parts[0] == name) return Uri.UnescapeDataString(parts[1].Replace('+', ' ')).Trim();
        }

        return null;
    }
}
