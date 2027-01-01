using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class RecordingEmailSender : IEmailSender
{
    public bool IsConfigured => true;
    public ConcurrentQueue<(string To, string Subject, string Body)> Sent { get; } = new();
    public Task<bool> SendAsync(string toEmail, string subject, string plainTextBody, CancellationToken ct = default)
    {
        Sent.Enqueue((toEmail, subject, plainTextBody));
        return Task.FromResult(true);
    }
}

public sealed class SecurityApiFactory : VinaFlashApiFactory
{
    public AccountLockClock Clock { get; } = new();
    public RecordingEmailSender Email { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDateTimeProvider>();
            services.AddSingleton<IDateTimeProvider>(Clock);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Email);
        });
    }
}

public sealed class AdminUserSecurityIntegrationTests : IClassFixture<SecurityApiFactory>
{
    private readonly SecurityApiFactory _factory;
    private const string Reason = "Support account recovery request";
    private static string Path(Guid id) => $"/api/admin/users/{id}/profile/security";

    public AdminUserSecurityIntegrationTests(SecurityApiFactory factory)
    {
        _factory = factory;
        _factory.Clock.UtcNow = AccountLockClock.NowMicroseconds();
    }

    [Fact]
    public async Task RejectsAnonymousNonAdminAndMissingUser()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();

        (await _factory.CreateClient().GetAsync(Path(user.Id))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await user.Client.GetAsync(Path(user.Id))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await user.Client.PostAsJsonAsync($"{Path(user.Id)}/password-reset", new AdminUserSecurityController.SendResetRequest(Reason, Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var missing = Guid.NewGuid();
        (await admin.Client.GetAsync(Path(missing))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.PostAsJsonAsync($"{Path(missing)}/password-reset", new AdminUserSecurityController.SendResetRequest(Reason, Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Snapshot_ReturnsPrivacyDeletionAiUsageAndActiveAiRestriction()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var now = _factory.Clock.UtcNow;

        await _factory.WithDbAsync(async db =>
        {
            db.UserPrivacyCompliances.Add(new UserPrivacyCompliance
            {
                UserId = user.Id, PolicyVersionAccepted = "2026-12", PolicyAcceptedAtUtc = now.AddDays(-5),
                AiTutorConsentGranted = true, MicrophoneConsentGranted = true, AnalyticsConsentGranted = false,
                DeletionRequestedAtUtc = now.AddHours(-2), ScheduledAnonymizationAtUtc = now.AddDays(14),
                DeletionReason = "Switching device", CreatedAt = now, UpdatedAt = now
            });
            db.AiTutorUsageLogs.Add(new AiTutorUsageLog
            {
                UserId = user.Id, UsageDateUtc = DateOnly.FromDateTime(now), TurnsUsed = 7,
                TotalPromptTokens = 1200, TotalCompletionTokens = 650, TotalEstimatedCostUsd = 0.0145m,
                CreatedAt = now, UpdatedAt = now
            });
            db.AiTutorSessions.Add(new AiTutorSession
            {
                UserId = user.Id, ScenarioCode = "cafe", ScenarioTitle = "Ordering coffee", CefrLevel = "A1",
                Status = AiTutorSessionStatus.Active, TurnCount = 7, EstimatedCostUsd = 0.0145m, CreatedAt = now, UpdatedAt = now
            });
            return await db.SaveChangesAsync();
        });

        // Restrict AI using existing restrictions endpoint
        (await admin.Client.PostAsJsonAsync($"/api/admin/users/{user.Id}/restrictions",
            new AdminUserRestrictionsController.CreateRestrictionRequest("Ai", "Abusive AI prompts", now.AddDays(7), Guid.NewGuid())))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var snap = (await admin.Client.GetFromJsonAsync<AdminUserSecurityController.SecuritySnapshot>(Path(user.Id)))!;
        snap.Security.HasPassword.Should().BeTrue();
        snap.Security.ResetEmailConfigured.Should().BeTrue();
        snap.Privacy.Initialized.Should().BeTrue();
        snap.Privacy.DeletionStatus.Should().Be("pending_deletion");
        snap.Privacy.DeletionReason.Should().Be("Switching device");
        snap.Privacy.AiTutorConsentGranted.Should().BeTrue();
        snap.Privacy.AnalyticsConsentGranted.Should().BeFalse();
        snap.AiUsage.TotalTurns.Should().Be(7);
        snap.AiUsage.TotalPromptTokens.Should().Be(1200);
        snap.AiUsage.TotalCompletionTokens.Should().Be(650);
        snap.AiUsage.SessionCount.Should().Be(1);
        snap.AiUsage.DailyLogs.Should().HaveCount(1);
        snap.AiUsage.RecentSessions.Should().ContainSingle(s => s.ScenarioTitle == "Ordering coffee");
        snap.AiUsage.ActiveRestriction.Should().NotBeNull();
        snap.AiUsage.ActiveRestriction!.Reason.Should().Be("Abusive AI prompts");
    }

    [Fact]
    public async Task PasswordReset_UsesExistingFlow_EnforcesIdempotencyRateLimitLockedAndAnonymizedGuards()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();

        // Validation
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/password-reset", new AdminUserSecurityController.SendResetRequest("abc", Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/password-reset", new AdminUserSecurityController.SendResetRequest(Reason, Guid.Empty))).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Send reset email + idempotent replay + key reuse + 1-min rate limit
        var key = Guid.NewGuid();
        var req = new AdminUserSecurityController.SendResetRequest(Reason, key);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/password-reset", req)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/password-reset", req)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var reused = await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/password-reset", new AdminUserSecurityController.SendResetRequest("Different reason", key));
        reused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await reused.Content.ReadAsStringAsync()).Should().Contain("SECURITY_KEY_REUSED");

        var rateLimited = await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/password-reset", new AdminUserSecurityController.SendResetRequest(Reason, Guid.NewGuid()));
        rateLimited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await rateLimited.Content.ReadAsStringAsync()).Should().Contain("SECURITY_RESET_RATE_LIMITED");

        _factory.Email.Sent.Count(e => e.To == user.Email).Should().Be(1);
        await _factory.WithDbAsync(async db =>
        {
            (await db.PasswordResetCodes.CountAsync(c => c.UserId == user.Id)).Should().Be(1);
            var audit = await db.AuditLogs.SingleAsync(a => a.Id == key);
            audit.Action.Should().Be("USER_PASSWORD_RESET_SEND");
            audit.EntityId.Should().Be(user.Id.ToString());
            return 0;
        });

        // Locked user -> 409 SECURITY_USER_LOCKED
        var lockedUser = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(async db =>
        {
            var u = await db.Users.SingleAsync(x => x.Id == lockedUser.Id);
            u.IsLocked = true;
            return await db.SaveChangesAsync();
        });
        var lockedRes = await admin.Client.PostAsJsonAsync($"{Path(lockedUser.Id)}/password-reset", new AdminUserSecurityController.SendResetRequest(Reason, Guid.NewGuid()));
        lockedRes.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await lockedRes.Content.ReadAsStringAsync()).Should().Contain("SECURITY_USER_LOCKED");

        // Anonymized user -> 409 SECURITY_USER_ANONYMIZED
        var anonUser = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(async db =>
        {
            db.UserPrivacyCompliances.Add(new UserPrivacyCompliance { UserId = anonUser.Id, AnonymizedAtUtc = _factory.Clock.UtcNow });
            return await db.SaveChangesAsync();
        });
        var anonRes = await admin.Client.PostAsJsonAsync($"{Path(anonUser.Id)}/password-reset", new AdminUserSecurityController.SendResetRequest(Reason, Guid.NewGuid()));
        anonRes.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await anonRes.Content.ReadAsStringAsync()).Should().Contain("SECURITY_USER_ANONYMIZED");
    }
}
