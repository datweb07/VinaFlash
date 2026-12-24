using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace VinaFlash.Api.Startup;

/// <summary>
/// Lấy IP thật của người dùng khi chạy sau Render (Cloudflare → bộ cân bằng tải của Render → container).
/// Middleware đọc X-Forwarded-For từ PHẢI sang TRÁI và dừng ở địa chỉ đầu tiên không thuộc proxy tin cậy,
/// nên phần client tự chèn ở bên trái không bao giờ được dùng.
/// </summary>
public static class ForwardedHeadersSetup
{
    public const string TrustProxyKey = "ForwardedHeaders:TrustProxy";

    // Mạng nội bộ của nền tảng + dải IP Cloudflare công bố tại https://www.cloudflare.com/ips (tra ngày 24/12/2026)
    private static readonly string[] TrustedNetworks =
    [
        "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "100.64.0.0/10", "127.0.0.0/8", "::1/128", "fc00::/7",
        "173.245.48.0/20", "103.21.244.0/22", "103.22.200.0/22", "103.31.4.0/22", "141.101.64.0/18",
        "108.162.192.0/18", "190.93.240.0/20", "188.114.96.0/20", "197.234.240.0/22", "198.41.128.0/17",
        "162.158.0.0/15", "104.16.0.0/13", "104.24.0.0/14", "172.64.0.0/13", "131.0.72.0/22",
        "2400:cb00::/32", "2606:4700::/32", "2803:f800::/32", "2405:b500::/32", "2405:8100::/32",
        "2a06:98c0::/29", "2c0f:f248::/32"
    ];

    /// <summary>
    /// Bật khi chạy trên Render (nền tảng tự đặt biến RENDER=true) hoặc khi cấu hình ForwardedHeaders__TrustProxy=true.
    /// Nơi khác thì bỏ qua header, vì client có thể kết nối thẳng và tự khai IP.
    /// </summary>
    public static bool ShouldTrustProxy(IConfiguration configuration) =>
        configuration.GetValue<bool?>(TrustProxyKey)
        ?? string.Equals(configuration["RENDER"], "true", StringComparison.OrdinalIgnoreCase);

    public static IApplicationBuilder UseTrustedForwardedHeaders(this WebApplication app)
    {
        if (!ShouldTrustProxy(app.Configuration)) return app;

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = null
        };
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        foreach (var network in TrustedNetworks)
        {
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        }

        return app.UseForwardedHeaders(options);
    }
}
