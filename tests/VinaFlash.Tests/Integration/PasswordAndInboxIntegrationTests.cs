using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Notifications;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Tests.Integration;

public sealed class PasswordAndInboxIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private sealed class FakeEmail : IEmailSender
    {
        public List<(string To, string Body)> Sent { get; } = [];
        public bool IsConfigured => true;

        public Task<bool> SendAsync(string toEmail, string subject, string textBody, CancellationToken ct = default)
        {
            Sent.Add((toEmail, textBody));
            return Task.FromResult(true);
        }
    }

    private readonly VinaFlashApiFactory _factory;
    private readonly FakeEmail _mail = new();

    public PasswordAndInboxIntegrationTests(VinaFlashApiFactory factory) => _factory = factory;

    private WebApplicationFactory<Program> WithMail() => _factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
    {
        services.RemoveAll<IEmailSender>();
        services.AddSingleton<IEmailSender>(_mail);
    }));

    private static async Task<(string Email, AuthResponse Auth)> RegisterAsync(HttpClient client)
    {
        string email = $"pw_{Guid.NewGuid():N}@vinaflash.vn";
        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "StrongPass123", "Người Thử"));
        return (email, (await response.Content.ReadFromJsonAsync<AuthResponse>())!);
    }

    private static string CodeIn(string body) => Regex.Match(body, @"\d{6}").Value;

    [Fact]
    public async Task WithoutEmailConfigured_ResetShouldBeHiddenAndRefused()
    {
        var client = _factory.CreateClient();

        (await client.GetFromJsonAsync<AuthFeaturesDto>("/api/auth/features"))!.PasswordReset.Should().BeFalse();
        (await client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest("a@b.vn")))
            .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task ForgotThenReset_ShouldChangePasswordAndRevokeOldSessions()
    {
        using var app = WithMail();
        var client = app.CreateClient();
        var (email, auth) = await RegisterAsync(client);

        var unknown = await client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest("khong_co@vinaflash.vn"));
        var known = await client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(email));
        known.StatusCode.Should().Be(unknown.StatusCode).And.Be(HttpStatusCode.NoContent);
        _mail.Sent.Should().ContainSingle().Which.To.Should().Be(email);
        string code = CodeIn(_mail.Sent[0].Body);

        (await client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(email, code, "yeu")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(email, code, "BrandNew123")))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(email, code, "Another1234")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest, "mã chỉ dùng một lần");

        (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "BrandNew123"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(auth.RefreshToken)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task FiveWrongCodes_ShouldLockTheCode()
    {
        using var app = WithMail();
        var client = app.CreateClient();
        var (email, _) = await RegisterAsync(client);
        await client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(email));
        string code = CodeIn(_mail.Sent[^1].Body);
        string wrong = code == "000000" ? "111111" : "000000";

        for (int i = 0; i < 5; i++)
        {
            await client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(email, wrong, "BrandNew123"));
        }

        (await client.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(email, code, "BrandNew123")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ChangePassword_ShouldNeedTheCurrentOneAndIssueANewSession()
    {
        var client = _factory.CreateClient();
        var (_, auth) = await RegisterAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        (await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("sai", "BrandNew123")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var changed = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("StrongPass123", "BrandNew123"));
        var fresh = (await changed.Content.ReadFromJsonAsync<AuthResponse>())!;

        (await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(fresh.RefreshToken))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(auth.RefreshToken))).StatusCode.Should().NotBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task FriendRequest_ShouldLandInInboxUnreadThenRead_EvenWithPushDisabled()
    {
        var sender = _factory.CreateClient();
        var receiver = _factory.CreateClient();
        var (_, a) = await RegisterAsync(sender);
        var (_, b) = await RegisterAsync(receiver);
        sender.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", a.AccessToken);
        receiver.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", b.AccessToken);

        using (var scope = _factory.Services.CreateScope())
        {
            var social = scope.ServiceProvider.GetRequiredService<VinaFlash.Application.Social.ISocialService>();
            (await social.SendFriendRequestAsync(a.User.Id, b.User.Id)).IsSuccess.Should().BeTrue();
        }

        var inbox = await receiver.GetFromJsonAsync<List<NotificationHistoryItemDto>>("/api/notifications/history");
        inbox.Should().ContainSingle(n => n.Category == NotificationCategory.FriendRequest && !n.IsRead && !n.WasDeliveredPush);

        (await receiver.PostAsync("/api/notifications/read", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await receiver.GetFromJsonAsync<List<NotificationHistoryItemDto>>("/api/notifications/history"))
            .Should().OnlyContain(n => n.IsRead);
    }

    [Fact]
    public async Task Campaign_ShouldReachEveryoneExactlyOnce()
    {
        var client = _factory.CreateClient();
        var (_, auth) = await RegisterAsync(client);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var campaign = new NotificationCampaign { Title = "Chào bạn", Body = "Có bài mới.", AudienceSegment = "Inactive3Days" };
        db.NotificationCampaigns.Add(campaign);
        await db.SaveChangesAsync();
        var sender = scope.ServiceProvider.GetRequiredService<ICampaignSender>();

        var first = (await sender.SendAsync(campaign.Id))!;
        var count = first.TargetCount;
        await sender.SendAsync(campaign.Id);

        first.Status.Should().Be("Sent");
        count.Should().BeGreaterThan(0);
        (await db.NotificationLogs.CountAsync(n => n.DedupeKey == $"campaign:{campaign.Id:N}")).Should().Be(count);
        (await db.NotificationLogs.CountAsync(n => n.UserId == auth.User.Id && n.Title == "Chào bạn")).Should().Be(1);
    }

    [Fact]
    public void Reminders_ShouldSkipTodayAfterStudyingAndOnlyProtectALiveStreak()
    {
        var offset = TimeSpan.FromHours(7);
        var noon = new DateTimeOffset(2026, 12, 24, 12, 0, 0, offset);
        var eight = new TimeOnly(20, 0);

        ReminderSchedule.NextDaily(noon, eight, studiedToday: false).Should().Be(new DateTimeOffset(2026, 12, 24, 20, 0, 0, offset));
        ReminderSchedule.NextDaily(noon, eight, studiedToday: true).Day.Should().Be(25);
        ReminderSchedule.NextDaily(noon.AddHours(9), eight, studiedToday: false).Day.Should().Be(25);

        ReminderSchedule.StreakReminder(noon, new DateOnly(2026, 12, 23), 3).Should().Be(new DateTimeOffset(2026, 12, 24, 21, 0, 0, offset));
        ReminderSchedule.StreakReminder(noon, new DateOnly(2026, 12, 24), 3)!.Value.Day.Should().Be(25);
        ReminderSchedule.StreakReminder(noon, new DateOnly(2026, 12, 22), 3).Should().BeNull("chuỗi đã đứt");
        ReminderSchedule.StreakReminder(noon, new DateOnly(2026, 12, 23), 1).Should().BeNull();
    }
}
