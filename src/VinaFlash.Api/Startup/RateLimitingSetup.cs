using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace VinaFlash.Api.Startup;

/// <summary>
/// Giới hạn tần suất: đã đăng nhập thì tính theo mã người dùng, chưa đăng nhập thì tính theo IP thật.
/// Phải đặt UseRateLimiter SAU UseAuthentication, nếu không mọi yêu cầu đều bị coi là chưa đăng nhập.
/// </summary>
public static class RateLimitingSetup
{
    public const string AuthLogin = "auth-login";
    public const string AuthRegister = "auth-register";
    public const string AuthRefresh = "auth-refresh";
    public const string AuthPassword = "auth-password";
    public const string AuthGoogle = "auth-google";
    public const string AttemptSubmit = "attempt-submit";
    public const string ShopPurchase = "shop-purchase";
    public const string SpeakingAssess = "speaking-assess";
    public const string FriendSearch = "friend-search";
    public const string InternalJobs = "internal-jobs";
    public const string PaymentCreate = "payment-create";
    public const string PaymentCheck = "payment-check";
    public const string EnergyChange = "energy-change";
    public const string PaymentWebhook = "payment-webhook";
    public const string PublicSite = "public-site";

    public static IServiceCollection AddVinaFlashRateLimiting(this IServiceCollection services, bool disabled)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteRejectionAsync;

            void AddFixedWindow(string policy, int permits, TimeSpan window, bool perIp) =>
                options.AddPolicy(policy, http => disabled
                    ? RateLimitPartition.GetNoLimiter("disabled")
                    : RateLimitPartition.GetFixedWindowLimiter(
                        perIp ? GetIpKey(http) : GetUserOrIpKey(http),
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = permits,
                            Window = window,
                            QueueLimit = 0
                        }));

            var minute = TimeSpan.FromMinutes(1);
            AddFixedWindow(AuthLogin, 10, minute, perIp: true);
            AddFixedWindow(AuthRegister, 10, TimeSpan.FromMinutes(10), perIp: true);
            AddFixedWindow(AuthRefresh, 30, minute, perIp: true);
            AddFixedWindow(AuthPassword, 10, TimeSpan.FromMinutes(10), perIp: true);
            AddFixedWindow(AuthGoogle, 30, minute, perIp: true);
            AddFixedWindow(InternalJobs, 10, minute, perIp: true);
            AddFixedWindow(PaymentCreate, 10, minute, perIp: false);
            AddFixedWindow(PaymentCheck, 12, minute, perIp: false);
            AddFixedWindow(EnergyChange, 60, minute, perIp: false);
            AddFixedWindow(PaymentWebhook, 300, minute, perIp: true);
            // Trang web gọi từ máy chủ Vercel nên nhiều người xem chung một địa chỉ
            AddFixedWindow(PublicSite, 120, minute, perIp: true);
            AddFixedWindow(AttemptSubmit, 30, minute, perIp: false);
            AddFixedWindow(ShopPurchase, 20, minute, perIp: false);
            AddFixedWindow(SpeakingAssess, 30, minute, perIp: false);
            AddFixedWindow(FriendSearch, 20, minute, perIp: false);
        });

        return services;
    }

    /// <summary>Không dùng Identity.Name: token của hệ thống không ánh xạ claim đó nên giá trị luôn rỗng.</summary>
    public static string GetUserOrIpKey(HttpContext http)
    {
        var userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return http.User.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(userId)
            ? $"user:{userId}"
            : GetIpKey(http);
    }

    public static string GetIpKey(HttpContext http)
    {
        var ip = http.Connection.RemoteIpAddress;
        if (ip is null) return "ip:unknown";
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();

        // Một thuê bao IPv6 thường có cả dải /64, tính theo địa chỉ đơn lẻ thì đổi địa chỉ là vượt được giới hạn.
        return ip.AddressFamily == AddressFamily.InterNetworkV6
            ? $"ip:{new IPNetwork(MaskTo64(ip), 64)}"
            : $"ip:{ip}";
    }

    private static IPAddress MaskTo64(IPAddress ip)
    {
        var bytes = ip.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes);
    }

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken ct)
    {
        var response = context.HttpContext.Response;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }

        await response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "TOO_MANY_REQUESTS",
                Detail = "Bạn thao tác hơi nhanh. Vui lòng đợi một lát rồi thử lại."
            },
            options: null,
            contentType: "application/problem+json",
            cancellationToken: ct);
    }
}
