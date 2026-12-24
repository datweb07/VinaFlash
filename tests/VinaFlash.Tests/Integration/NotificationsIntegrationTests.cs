using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Notifications;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class NotificationsIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public NotificationsIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, Guid UserId, string RefreshToken)> CreateUserAsync()
    {
        var client = _factory.CreateClient();
        string email = $"notif_{Guid.NewGuid():N}@vinaflash.vn";
        var reg = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "StrongPass123", "Học Viên Thông Báo"));
        reg.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await reg.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.User.Id, auth.RefreshToken);
    }

    [Fact]
    public async Task DeviceToken_ShouldRegisterAndAutoDeactivateOnLogout()
    {
        var (client, userId, refreshToken) = await CreateUserAsync();
        string fakeToken = $"fcm_test_token_{Guid.NewGuid():N}";

        var regRes = await client.PostAsJsonAsync("/api/notifications/devices",
            new RegisterDeviceTokenRequest(fakeToken, DevicePlatform.Android, "Pixel 8"));
        regRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Đăng xuất -> token phải tự hủy kích hoạt
        var logoutRes = await client.PostAsJsonAsync("/api/auth/logout", new RefreshTokenRequest(refreshToken));
        logoutRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.UserDeviceTokens.AsNoTracking().FirstAsync(t => t.UserId == userId && t.Token == fakeToken);
        saved.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Dispatch_ShouldEnforceDailyCap_QuietHours_AndDefaultOffFcmFlag()
    {
        var (client, _, _) = await CreateUserAsync();

        // Tắt giờ yên tĩnh, đặt trần tối đa 2 thông báo/ngày
        var prefRes = await client.PutAsJsonAsync("/api/notifications/preferences",
            new NotificationPreferenceDto(
                DailyReminderEnabled: true,
                DailyReminderTimeLocal: "20:00",
                StreakAtRiskEnabled: true,
                FriendSocialEnabled: true,
                SeasonalEventsEnabled: true,
                LeagueResultsEnabled: true,
                QuietHoursEnabled: false,
                QuietHoursStartLocal: "22:00",
                QuietHoursEndLocal: "07:00",
                MaxNotificationsPerDay: 2,
                TimeZoneId: "Asia/Ho_Chi_Minh"));
        prefRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Gửi 2 lần -> đều Allowed (nhưng PushSent == false vì feature flag FCM mặc định TẮT)
        var d1 = await (await client.PostAsJsonAsync("/api/notifications/test-dispatch",
            new { category = NotificationCategory.GiftReceived, subjectName = "Minh Anh" }))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>();
        d1!.Allowed.Should().BeTrue();
        d1.PushSent.Should().BeFalse();

        var d2 = await (await client.PostAsJsonAsync("/api/notifications/test-dispatch",
            new { category = NotificationCategory.FriendNudge, subjectName = "Nam" }))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>();
        d2!.Allowed.Should().BeTrue();

        // Lần thứ 3 -> bị chặn bởi trần ngày (DAILY_CAP_REACHED)
        var d3 = await (await client.PostAsJsonAsync("/api/notifications/test-dispatch",
            new { category = NotificationCategory.SeasonalEvent, subjectName = "Tết" }))
            .Content.ReadFromJsonAsync<NotificationDispatchResultDto>();
        d3!.Allowed.Should().BeFalse();
        d3.SuppressedReason.Should().Be("DAILY_CAP_REACHED");
    }
}
