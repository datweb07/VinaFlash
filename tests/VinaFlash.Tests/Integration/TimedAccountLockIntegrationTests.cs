using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class AccountLockClock : IDateTimeProvider
{
    public static DateTime NowMicroseconds()
    {
        var now = DateTime.UtcNow;
        return new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerMicrosecond), DateTimeKind.Utc);
    }

    public DateTime UtcNow { get; set; } = NowMicroseconds();
}

public sealed class TimedAccountLockApiFactory : VinaFlashApiFactory
{
    public AccountLockClock Clock { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDateTimeProvider>();
            services.AddSingleton<IDateTimeProvider>(Clock);
        });
    }
}

public sealed class TimedAccountLockIntegrationTests : IClassFixture<TimedAccountLockApiFactory>
{
    private readonly TimedAccountLockApiFactory _factory;
    private const string Reason = "Kiểm tra khóa tài khoản";
    public TimedAccountLockIntegrationTests(TimedAccountLockApiFactory factory)
    {
        _factory = factory;
        _factory.Clock.UtcNow = AccountLockClock.NowMicroseconds();
    }

    private static string Path(Guid id) => $"/api/admin/users/{id}/lock-until";
    private static object Lock(int days = 7, Guid? key = null, string reason = Reason) =>
        new { lockDays = days, reason, idempotencyKey = key ?? Guid.NewGuid() };
    private static object Unlock(Guid? key = null) => new { reason = "Đã xem xét và mở khóa", idempotencyKey = key ?? Guid.NewGuid() };

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(30)]
    public async Task Presets_UseServerTime_AndAuditBeforeAfter(int days)
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var key = Guid.NewGuid();
        var start = _factory.Clock.UtcNow;
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(days, key, $"  {Reason}  "))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await _factory.WithDbAsync(async db =>
        {
            var row = await db.Users.SingleAsync(u => u.Id == user.Id);
            row.IsLocked.Should().BeFalse();
            row.LockoutEnd.Should().Be(new DateTimeOffset(start.AddDays(days)));
            row.LockReason.Should().Be(Reason);
            (await db.RefreshTokens.Where(t => t.UserId == user.Id).ToListAsync()).Should().OnlyContain(t => t.RevokedAt == start);
            var audit = await db.AuditLogs.SingleAsync(a => a.Id == key);
            audit.ActorUserId.Should().Be(admin.Id);
            audit.Action.Should().Be("USER_TIMED_LOCK");
            audit.EntityId.Should().Be(user.Id.ToString());
            using var metadata = JsonDocument.Parse(audit.MetadataJson!);
            metadata.RootElement.GetProperty("before").GetProperty("isLocked").GetBoolean().Should().BeFalse();
            metadata.RootElement.GetProperty("after").GetProperty("isLocked").GetBoolean().Should().BeTrue();
            (await db.UserReports.AnyAsync(r => r.ReportedUserId == user.Id)).Should().BeFalse();
            return 0;
        });
    }

    [Fact]
    public async Task CustomTime_StoresUtc_AndExpiresAtExactBoundary_EvenWithCachedDenial()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var end = new DateTimeOffset(_factory.Clock.UtcNow.AddSeconds(20)).ToOffset(TimeSpan.FromHours(7));
        (await user.Client.GetAsync("/api/progress/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), new { reason = Reason, endsAtUtc = end, idempotencyKey = Guid.NewGuid() })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _factory.WithDbAsync(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.LockoutEnd).SingleAsync())).Should().Be(end.ToUniversalTime());
        _factory.Clock.UtcNow = end.UtcDateTime.AddTicks(-1);
        (await user.Client.GetAsync("/api/progress/summary")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(user.Email, TestAccounts.Password))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(user.Auth.RefreshToken))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        _factory.Clock.UtcNow = end.UtcDateTime;
        (await user.Client.GetAsync("/api/progress/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(user.Email, TestAccounts.Password))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(user.Auth.RefreshToken))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var profile = await admin.Client.GetFromJsonAsync<JsonElement>($"/api/admin/users/{user.Id}/profile");
        profile.GetProperty("isLocked").GetBoolean().Should().BeFalse();
        profile.GetProperty("lockReason").ValueKind.Should().Be(JsonValueKind.Null);
        profile.GetProperty("lockoutEnd").ValueKind.Should().Be(JsonValueKind.Null);
        var detail = await admin.Client.GetFromJsonAsync<AdminUserDetailDto>($"/api/admin/users/{user.Id}");
        detail!.IsLocked.Should().BeFalse();
        var list = await admin.Client.GetFromJsonAsync<JsonElement>($"/api/admin/users?search={user.Email}&isLocked=false");
        list.GetProperty("totalCount").GetInt32().Should().Be(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(-1)]
    [InlineData(365)]
    public async Task InvalidPreset_IsRejected(int days)
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(days))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _factory.WithDbAsync(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.LockoutEnd).SingleAsync())).Should().BeNull();
    }

    [Fact]
    public async Task InvalidRequests_DoNotWriteOrRevokeTokens()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        object[] requests = [
            new { reason = Reason, idempotencyKey = Guid.NewGuid() },
            new { reason = Reason, lockDays = 7, endsAtUtc = _factory.Clock.UtcNow.AddDays(1), idempotencyKey = Guid.NewGuid() },
            new { reason = Reason, endsAtUtc = _factory.Clock.UtcNow, idempotencyKey = Guid.NewGuid() },
            new { reason = Reason, endsAtUtc = _factory.Clock.UtcNow.AddDays(-1), idempotencyKey = Guid.NewGuid() },
            Lock(reason: "  a  "), Lock(reason: new string('a', 301)), Lock(key: Guid.Empty),
            new { lockDays = 7, idempotencyKey = Guid.NewGuid() },
            new { reason = Reason, endsAtUtc = "not-a-date", idempotencyKey = Guid.NewGuid() }
        ];
        foreach (var request in requests)
            (await admin.Client.PostAsJsonAsync(Path(user.Id), request)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.EntityId == user.Id.ToString()))).Should().Be(0);
        (await user.Client.GetAsync("/api/progress/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(user.Auth.RefreshToken))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Authorization_Self_AdminAndMissingTarget_AreProtected()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var otherAdmin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        (await _factory.CreateClient().PostAsJsonAsync(Path(user.Id), Lock())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await user.Client.PostAsJsonAsync(Path(user.Id), Lock())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await user.Client.PostAsJsonAsync(Path(user.Id) + "/revoke", Unlock())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.Client.PostAsJsonAsync(Path(admin.Id), Lock())).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(Path(otherAdmin.Id), Lock())).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync(Path(Guid.NewGuid()), Lock())).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await otherAdmin.Client.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task IdenticalRetries_DoNotExtendOrDuplicate_AndCannotRelockAfterUnlock()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var key = Guid.NewGuid();
        var request = Lock(key: key);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), request)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var end = await _factory.WithDbAsync(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.LockoutEnd).SingleAsync());
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(1);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), request)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _factory.WithDbAsync(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.LockoutEnd).SingleAsync())).Should().Be(end);
        (await admin.Client.PostAsJsonAsync(Path(user.Id) + "/revoke", Unlock())).StatusCode.Should().Be(HttpStatusCode.NoContent);
        _factory.Clock.UtcNow = end!.Value.UtcDateTime.AddSeconds(1);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), request)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _factory.WithDbAsync(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.LockoutEnd).SingleAsync())).Should().BeNull();
        (await _factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.Id == key))).Should().Be(1);
    }

    [Fact]
    public async Task KeyReuse_WithDifferentPayloadActorTargetOrOperation_IsRejected()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var otherAdmin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        var key = Guid.NewGuid();
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(key: key))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(30, key))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync(Path(other.Id), Lock(key: key))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await otherAdmin.Client.PostAsJsonAsync(Path(user.Id), Lock(key: key))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync(Path(user.Id) + "/revoke", Unlock(key))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await other.Client.GetAsync("/api/progress/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ConcurrentIdenticalRequests_CreateOneLockAndAudit()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var key = Guid.NewGuid();
        var request = Lock(key: key);
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => admin.Client.PostAsJsonAsync(Path(user.Id), request)));
        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NoContent);
        (await _factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.Id == key))).Should().Be(1);
    }

    [Fact]
    public async Task ConcurrentDifferentRequests_NeverLoseASuccessfulLongerLock()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var key7 = Guid.NewGuid();
        var key30 = Guid.NewGuid();
        var responses = await Task.WhenAll(admin.Client.PostAsJsonAsync(Path(user.Id), Lock(7, key7)), admin.Client.PostAsJsonAsync(Path(user.Id), Lock(30, key30)));
        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NoContent || r.StatusCode == HttpStatusCode.Conflict);
        responses.Should().Contain(r => r.StatusCode == HttpStatusCode.NoContent);
        if (responses[1].StatusCode == HttpStatusCode.NoContent)
            (await _factory.WithDbAsync(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.LockoutEnd).SingleAsync())).Should().Be(new DateTimeOffset(_factory.Clock.UtcNow.AddDays(30)));
        (await _factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.EntityId == user.Id.ToString()))).Should().Be(responses.Count(r => r.StatusCode == HttpStatusCode.NoContent));
    }

    [Fact]
    public async Task ExistingLongerOrPermanentLock_IsNotShortened_AndCanExtend()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(7))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(1))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(30))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"/api/admin/users/{user.Id}/lock", new { reason = "Khóa vô thời hạn" })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(30))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync(Path(user.Id) + "/revoke", Unlock())).StatusCode.Should().Be(HttpStatusCode.Conflict);
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddDays(31);
        (await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(user.Email, TestAccounts.Password))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await admin.Client.PostAsync($"/api/admin/users/{user.Id}/unlock", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task EarlyUnlock_InvalidatesCache_AndReplayCannotUndoLaterLock()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock())).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await user.Client.GetAsync("/api/progress/summary")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var key = Guid.NewGuid();
        (await admin.Client.PostAsJsonAsync(Path(user.Id) + "/revoke", Unlock(key))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await user.Client.GetAsync("/api/progress/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(30))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync(Path(user.Id) + "/revoke", Unlock(key))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await user.Client.GetAsync("/api/progress/summary")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.Id == key))).Should().Be(1);
    }

    [Fact]
    public async Task TimedUnlock_DoesNotRemoveBehaviorRestrictions()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        (await admin.Client.PostAsJsonAsync($"/api/admin/users/{user.Id}/restrictions", new { behavior = "Friendships", reason = Reason, idempotencyKey = Guid.NewGuid() })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock())).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync(Path(user.Id) + "/revoke", Unlock())).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _factory.WithDbAsync(db => db.UserBehaviorRestrictions.CountAsync(r => r.UserId == user.Id && r.RevokedAtUtc == null))).Should().Be(1);
    }

    [Fact]
    public async Task ModerationLock_UsesSameClock_AndCannotShortenDirectLock()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var reporter = await _factory.CreateAccountAsync();
        var reportId = Guid.NewGuid();
        await _factory.WithDbAsync(async db =>
        {
            db.UserReports.Add(new UserReport { Id = reportId, ReporterUserId = reporter.Id, ReportedUserId = user.Id, Reason = ReportReason.Spam });
            return await db.SaveChangesAsync();
        });
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(30))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddDays(1);
        (await admin.Client.PostAsJsonAsync($"/api/admin/moderation/reports/{reportId}/resolve", new { resolutionStatus = 3, actionNote = "Kiểm tra báo cáo", lockReportedUser = true, lockDays = 7 })).StatusCode.Should().Be(HttpStatusCode.OK);
        var row = await _factory.WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id));
        row.LockReason.Should().Be(Reason);
        row.LockoutEnd.Should().Be(new DateTimeOffset(_factory.Clock.UtcNow.AddDays(29)));
        (await admin.Client.PostAsJsonAsync(Path(user.Id) + "/revoke", Unlock())).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"/api/admin/moderation/reports/{reportId}/resolve", new { resolutionStatus = 3, actionNote = "Kiểm tra báo cáo", lockReportedUser = true, lockDays = 7 })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _factory.WithDbAsync(db => db.Users.Where(u => u.Id == user.Id).Select(u => u.LockoutEnd).SingleAsync())).Should().Be(new DateTimeOffset(_factory.Clock.UtcNow.AddDays(7)));
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(1))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync(Path(user.Id), Lock(30))).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
