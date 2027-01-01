using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.Notifications;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class AdminDirectNotificationsIntegrationTests : IClassFixture<TimedAccountLockApiFactory>
{
    private readonly TimedAccountLockApiFactory _factory;
    private const string Reason = "Support warning for learner account";
    private const string Endpoint = "/api/admin/notifications/direct";

    public AdminDirectNotificationsIntegrationTests(TimedAccountLockApiFactory factory)
    {
        _factory = factory;
        _factory.Clock.UtcNow = AccountLockClock.NowMicroseconds();
    }

    private static AdminDirectNotificationsController.DirectSendRequest Req(
        IReadOnlyList<Guid> userIds,
        string title = "Thông báo hỗ trợ",
        string body = "Tài khoản của bạn vừa được hỗ trợ kiểm tra tiến độ.",
        bool inboxOnly = false,
        string reason = Reason,
        Guid? key = null) =>
        new(userIds, title, body, inboxOnly, reason, key ?? Guid.NewGuid());

    [Fact]
    public async Task RejectsAnonymousNonAdminMissingUsersAndInvalidPayloads()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();

        (await _factory.CreateClient().PostAsJsonAsync(Endpoint, Req([user.Id]))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await user.Client.PostAsJsonAsync(Endpoint, Req([user.Id]))).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var missing = await admin.Client.PostAsJsonAsync(Endpoint, Req([Guid.NewGuid()]));
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await missing.Content.ReadAsStringAsync()).Should().Contain("NOTIFICATION_USER_NOT_FOUND");

        // Validation checks
        (await admin.Client.PostAsJsonAsync(Endpoint, Req([]))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(Endpoint, Req(Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()).ToList()))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(Endpoint, Req([user.Id], title: "a"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(Endpoint, Req([user.Id], body: "a"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(Endpoint, Req([user.Id], reason: "abcd"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(Endpoint, Req([user.Id], key: Guid.Empty))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SingleAndMultiUserSend_SeparatesInboxAndPushStatus_SupportsIdempotencyAndAudit()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var u1 = await _factory.CreateAccountAsync();
        var u2 = await _factory.CreateAccountAsync();

        // Register an active Android device token for u2 only; disable quiet hours on u1 so test is time-of-day independent
        await _factory.WithDbAsync(async db =>
        {
            db.NotificationPreferences.Add(new NotificationPreference
            {
                UserId = u1.Id, QuietHoursEnabled = false, CreatedAt = _factory.Clock.UtcNow, UpdatedAt = _factory.Clock.UtcNow
            });
            db.UserDeviceTokens.Add(new UserDeviceToken
            {
                UserId = u2.Id, Token = $"fcm-token-{Guid.NewGuid():N}", Platform = DevicePlatform.Android,
                DeviceName = "Pixel Test", IsActive = true, CreatedAt = _factory.Clock.UtcNow, UpdatedAt = _factory.Clock.UtcNow
            });
            return await db.SaveChangesAsync();
        });

        // 1. Single-user inbox-only send
        var singleKey = Guid.NewGuid();
        var singleReq = Req([u1.Id], title: "Cảnh báo nhắc nhở", body: "Vui lòng giữ nội dung hồ sơ phù hợp.", inboxOnly: true, key: singleKey);
        var singleRes = await admin.Client.PostAsJsonAsync(Endpoint, singleReq);
        singleRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var singleBody = (await singleRes.Content.ReadFromJsonAsync<AdminDirectNotificationsController.DirectSendResult>())!;
        singleBody.TargetCount.Should().Be(1);
        singleBody.InboxDeliveredCount.Should().Be(1);
        singleBody.PushAcceptedCount.Should().Be(0);
        singleBody.InboxOnly.Should().BeTrue();
        singleBody.Recipients.Single().InboxDelivered.Should().BeTrue();
        singleBody.Recipients.Single().PushStatus.Should().Be("inbox_only");

        // Replay with exact same key -> returns same result without duplicating NotificationLog
        var replayRes = await admin.Client.PostAsJsonAsync(Endpoint, singleReq);
        replayRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Reuse key with different payload -> 409 NOTIFICATION_KEY_REUSED
        var conflict = await admin.Client.PostAsJsonAsync(Endpoint, Req([u1.Id], title: "Khác", key: singleKey));
        conflict.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await conflict.Content.ReadAsStringAsync()).Should().Contain("NOTIFICATION_KEY_REUSED");

        // Learner u1 sees the message in their inbox (exactly once!)
        var history = (await u1.Client.GetFromJsonAsync<List<NotificationHistoryItemDto>>("/api/notifications/history"))!;
        history.Count(h => h.Title == "Cảnh báo nhắc nhở").Should().Be(1);

        // Single-user audit is attached to EntityType = "User" so it appears in user profile audit tab
        await _factory.WithDbAsync(async db =>
        {
            var audit = await db.AuditLogs.SingleAsync(a => a.Id == singleKey);
            audit.Action.Should().Be("NOTIFICATION_DIRECT_SEND");
            audit.EntityType.Should().Be("User");
            audit.EntityId.Should().Be(u1.Id.ToString());
            return 0;
        });

        // 2. Multi-user send (u1 without device token, u2 with Android token)
        var multiKey = Guid.NewGuid();
        var multiRes = await admin.Client.PostAsJsonAsync(Endpoint, Req([u1.Id, u2.Id], title: "Hỗ trợ nhóm", body: "Hệ thống đã hoàn tất đối soát.", inboxOnly: false, key: multiKey));
        multiRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var multiBody = (await multiRes.Content.ReadFromJsonAsync<AdminDirectNotificationsController.DirectSendResult>())!;
        multiBody.TargetCount.Should().Be(2);
        multiBody.InboxDeliveredCount.Should().Be(2);
        multiBody.Recipients.Single(r => r.UserId == u1.Id).PushStatus.Should().Be("no_device_token");
        multiBody.Recipients.Single(r => r.UserId == u2.Id).ActiveDeviceTokens.Should().Be(1);
        multiBody.Recipients.Single(r => r.UserId == u2.Id).InboxDelivered.Should().BeTrue();

        var u2History = (await u2.Client.GetFromJsonAsync<List<NotificationHistoryItemDto>>("/api/notifications/history"))!;
        u2History.Should().Contain(h => h.Title == "Hỗ trợ nhóm");
    }

    [Fact]
    public async Task AnonymizedUser_IsRejected()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(async db =>
        {
            db.UserPrivacyCompliances.Add(new UserPrivacyCompliance { UserId = user.Id, AnonymizedAtUtc = _factory.Clock.UtcNow });
            return await db.SaveChangesAsync();
        });

        var res = await admin.Client.PostAsJsonAsync(Endpoint, Req([user.Id]));
        res.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await res.Content.ReadAsStringAsync()).Should().Contain("NOTIFICATION_USER_ANONYMIZED");
    }
}
