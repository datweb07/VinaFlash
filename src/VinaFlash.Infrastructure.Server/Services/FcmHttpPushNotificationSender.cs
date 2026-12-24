using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VinaFlash.Application.Notifications;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>
/// Cổng gửi Push Notification qua FCM HTTP v1 thuần HttpClient (0 package ngoài).
/// Đặt sau feature flag AppSetting 'notifications.fcm.enabled' (mặc định TẮT).
/// Tuyệt đối không ghi log device token hay bearer token.
/// </summary>
public sealed class FcmHttpPushNotificationSender : IPushNotificationSender
{
    private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromSeconds(10) };

    private readonly AppDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly ILogger<FcmHttpPushNotificationSender> _logger;

    public FcmHttpPushNotificationSender(
        AppDbContext db,
        IConfiguration configuration,
        ILogger<FcmHttpPushNotificationSender> logger)
    {
        _db = db;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<bool> SendAsync(
        string deviceToken,
        string title,
        string body,
        NotificationCategory category,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(deviceToken)) return false;

        // 1. Kiểm tra Feature Flag (mặc định TẮT)
        var flag = await _db.AppSettings.AsNoTracking()
            .Where(s => s.Key == NotificationPolicyEngine.FcmFeatureFlagKey)
            .Select(s => s.ValueJson)
            .FirstOrDefaultAsync(ct);

        bool enabled = string.Equals(flag?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
        if (!enabled)
        {
            return false;
        }

        // 2. Đọc cấu hình từ User Secrets / Biến môi trường (không hard-code secret)
        string? projectId = _configuration["Fcm:ProjectId"];
        string? bearerToken = _configuration["Fcm:BearerToken"];
        if (string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(bearerToken))
        {
            _logger.LogWarning("FCM feature flag đang bật nhưng thiếu Fcm:ProjectId hoặc Fcm:BearerToken.");
            return false;
        }

        try
        {
            using var req = new HttpRequestMessage(
                HttpMethod.Post,
                $"https://fcm.googleapis.com/v1/projects/{projectId.Trim()}/messages:send");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken.Trim());
            req.Content = JsonContent.Create(new
            {
                message = new
                {
                    token = deviceToken,
                    notification = new { title, body },
                    data = new { category = category.ToString() }
                }
            });

            using var resp = await SharedHttp.SendAsync(req, ct);
            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không gửi được push FCM cho danh mục {Category}.", category);
            return false;
        }
    }
}
