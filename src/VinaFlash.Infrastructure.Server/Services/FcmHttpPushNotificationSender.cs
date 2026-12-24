using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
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
    private readonly FcmAccessTokenProvider _tokens;
    private readonly ILogger<FcmHttpPushNotificationSender> _logger;

    public FcmHttpPushNotificationSender(
        AppDbContext db,
        FcmAccessTokenProvider tokens,
        ILogger<FcmHttpPushNotificationSender> logger)
    {
        _db = db;
        _tokens = tokens;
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

        // 2. Mã truy cập tự tạo từ tài khoản dịch vụ (biến môi trường, không nằm trong mã nguồn)
        try
        {
            var access = await _tokens.GetAsync(ct);
            if (access is null)
            {
                _logger.LogWarning("FCM đang bật nhưng thiếu Fcm:ServiceAccountJson hợp lệ.");
                return false;
            }

            using var req = new HttpRequestMessage(
                HttpMethod.Post,
                $"https://fcm.googleapis.com/v1/projects/{access.ProjectId}/messages:send");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access.Token);
            // Chỉ gửi phần dữ liệu: app tự dựng thông báo để chọn đúng kênh và mở đúng màn hình
            req.Content = JsonContent.Create(new
            {
                message = new
                {
                    token = deviceToken,
                    android = new { priority = "HIGH" },
                    data = new { category = category.ToString(), title, body }
                }
            });

            using var resp = await SharedHttp.SendAsync(req, ct);
            if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                // UNREGISTERED: app đã bị gỡ hoặc mã đã đổi, đừng gửi vào đó nữa
                await _db.UserDeviceTokens.Where(t => t.Token == deviceToken)
                    .ExecuteUpdateAsync(set => set.SetProperty(t => t.IsActive, false), ct);
            }

            return resp.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không gửi được push FCM cho danh mục {Category}.", category);
            return false;
        }
    }
}
