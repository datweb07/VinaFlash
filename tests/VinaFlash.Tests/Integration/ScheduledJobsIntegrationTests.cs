using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Jobs;

namespace VinaFlash.Tests.Integration;

public sealed class ScheduledJobsIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private const string Maintenance = "daily-maintenance";
    private readonly VinaFlashApiFactory _factory;

    public ScheduledJobsIntegrationTests(VinaFlashApiFactory factory) => _factory = factory;

    private async Task<HttpResponseMessage> RunJobAsync(string name, string? key = VinaFlashApiFactory.JobSecret)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/internal/jobs/{name}");
        if (key is not null) request.Headers.Add("X-Job-Key", key);
        return await _factory.CreateClient().SendAsync(request);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("sai-khoa")]
    [InlineData(VinaFlashApiFactory.JobSecret + "x")]
    public async Task WrongOrMissingKey_IsRejected(string? key) =>
        (await RunJobAsync(Maintenance, key)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task UserToken_CannotReplaceJobKey()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        (await admin.Client.PostAsync($"/api/internal/jobs/{Maintenance}", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task UnknownJob_Returns404() =>
        (await RunJobAsync("khong-co")).StatusCode.Should().Be(HttpStatusCode.NotFound);

    [Fact]
    public async Task RunningJob_BlocksSecondRun_ButStaleRunDoesNot()
    {
        const string job = "league-settle";
        var lockId = await AddRunAsync(job, DateTime.UtcNow, JobRunStatus.Running);
        (await RunJobAsync(job)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Máy chủ bị tắt giữa chừng: khóa cũ phải tự hết hạn
        await _factory.WithDbAsync(db => db.JobRuns.Where(j => j.Id == lockId)
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.StartedAtUtc, DateTime.UtcNow - JobRunner.StaleAfter - TimeSpan.FromMinutes(1))));
        (await RunJobAsync(job)).StatusCode.Should().Be(HttpStatusCode.OK);

        var old = await _factory.WithDbAsync(db => db.JobRuns.AsNoTracking().SingleAsync(j => j.Id == lockId));
        old.Status.Should().Be(JobRunStatus.Failed);
        old.Error.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task LeagueSettle_FinalizesEndedSeason_AndIsSafeToRepeat()
    {
        var season = new LeagueSeason
        {
            WeekKey = "2020-W01",
            StartsAtUtc = new DateTime(2019, 12, 30, 0, 0, 0, DateTimeKind.Utc),
            EndsAtUtc = new DateTime(2020, 1, 6, 0, 0, 0, DateTimeKind.Utc)
        };
        await _factory.WithDbAsync(db => { db.LeagueSeasons.Add(season); return db.SaveChangesAsync(); });

        (await RunJobAsync(Maintenance)).StatusCode.Should().Be(HttpStatusCode.OK);
        var finalized = await _factory.WithDbAsync(db => db.LeagueSeasons.AsNoTracking().SingleAsync(s => s.Id == season.Id));
        finalized.IsFinalized.Should().BeTrue();

        (await RunJobAsync(Maintenance)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _factory.WithDbAsync(db => db.LeagueSeasons.AsNoTracking().SingleAsync(s => s.Id == season.Id)))
            .FinalizedAtUtc.Should().Be(finalized.FinalizedAtUtc);
    }

    [Fact]
    public async Task Maintenance_DeletesOldLogs_ButKeepsRecentOnesAndWalletLedger()
    {
        var user = await _factory.CreateAccountAsync();
        var now = DateTime.UtcNow;
        var oldEvent = NewEvent(user.Id, now.AddDays(-91));
        var newEvent = NewEvent(user.Id, now.AddDays(-89));
        var wallet = new Wallet { UserId = user.Id };
        var ledger = new WalletTransaction
        {
            Wallet = wallet, UserId = user.Id, Amount = 5, BalanceAfter = 5,
            IdempotencyKey = $"old:{user.Id:N}", CreatedAt = now.AddYears(-2)
        };
        await _factory.WithDbAsync(async db =>
        {
            if (await db.Wallets.FirstOrDefaultAsync(w => w.UserId == user.Id) is { } existing) ledger.Wallet = existing;
            db.AddRange(oldEvent, newEvent, ledger);
            return await db.SaveChangesAsync();
        });
        var oldRun = await AddRunAsync(Maintenance, now.AddDays(-31), JobRunStatus.Succeeded);

        (await RunJobAsync(Maintenance)).StatusCode.Should().Be(HttpStatusCode.OK);

        await _factory.WithDbAsync(async db =>
        {
            (await db.ActivityEvents.IgnoreQueryFilters().AnyAsync(e => e.Id == oldEvent.Id)).Should().BeFalse();
            (await db.ActivityEvents.IgnoreQueryFilters().AnyAsync(e => e.Id == newEvent.Id)).Should().BeTrue();
            (await db.WalletTransactions.AnyAsync(t => t.Id == ledger.Id)).Should().BeTrue();
            (await db.JobRuns.AnyAsync(j => j.Id == oldRun)).Should().BeFalse();
            return true;
        });
    }

    [Fact]
    public async Task AccountDeletion_OneBrokenAccountDoesNotBlockOthers_AndIsRetried()
    {
        var broken = await _factory.CreateAccountAsync();
        var healthy = await _factory.CreateAccountAsync();
        var bystander = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(async db =>
        {
            db.Decks.Add(new Deck { UserId = healthy.Id, Name = "Nhật ký riêng của tôi" });
            db.Decks.Add(new Deck { UserId = bystander.Id, Name = "Bộ thẻ người khác" });
            return await db.SaveChangesAsync();
        });

        // Gây lỗi có chủ đích: người ngoài cuộc đang giữ đúng tên đăng nhập mà tài khoản "broken" sẽ được đổi thành
        await SetNormalizedNameAsync(bystander.Id, $"deleted_{broken.Id:N}@anon.vinaflash.local".ToUpperInvariant());
        await ScheduleDeletionAsync(broken.Id, DateTime.UtcNow.AddDays(-2));
        await ScheduleDeletionAsync(healthy.Id, DateTime.UtcNow.AddDays(-1));

        var response = await RunJobAsync(Maintenance);
        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError, "lỗi một phần phải làm workflow đỏ lên");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("status").GetString().Should().Be("PartiallyFailed");
        body.GetProperty("failed").GetInt32().Should().Be(1);

        await _factory.WithDbAsync(async db =>
        {
            var gone = await db.Users.AsNoTracking().SingleAsync(u => u.Id == healthy.Id);
            gone.Email.Should().NotBe(healthy.Email);
            gone.PasswordHash.Should().BeNull();
            (await db.Decks.IgnoreQueryFilters().AnyAsync(d => d.UserId == healthy.Id)).Should().BeFalse();
            (await db.RefreshTokens.IgnoreQueryFilters().AnyAsync(t => t.UserId == healthy.Id)).Should().BeFalse();
            (await db.Decks.AnyAsync(d => d.UserId == bystander.Id)).Should().BeTrue();

            // Tài khoản lỗi được hoàn tác trọn vẹn, không bị xóa dở
            var kept = await db.Users.AsNoTracking().SingleAsync(u => u.Id == broken.Id);
            kept.Email.Should().Be(broken.Email);
            (await db.RefreshTokens.AnyAsync(t => t.UserId == broken.Id)).Should().BeTrue();
            return true;
        });

        // Token cũ và mật khẩu cũ của tài khoản đã xóa đều vô hiệu ngay
        (await healthy.Client.GetAsync("/api/progress/summary")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(healthy.Email, TestAccounts.Password)))
            .IsSuccessStatusCode.Should().BeFalse();
        (await _factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(healthy.Auth.RefreshToken)))
            .IsSuccessStatusCode.Should().BeFalse();

        // Hết nguyên nhân thì lần sau tự xử lý nốt
        await SetNormalizedNameAsync(bystander.Id, bystander.Email.ToUpperInvariant());
        (await RunJobAsync(Maintenance)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _factory.WithDbAsync(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == broken.Id)))
            .Email.Should().NotBe(broken.Email);
    }

    [Fact]
    public async Task JobRuns_AreVisibleToAdminsOnly()
    {
        await RunJobAsync(Maintenance);
        var user = await _factory.CreateAccountAsync();
        (await user.Client.GetAsync("/api/admin/job-runs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var admin = await _factory.CreateAccountAsync(admin: true);
        var runs = await admin.Client.GetFromJsonAsync<JsonElement>("/api/admin/job-runs");
        runs.EnumerateArray().Should().Contain(r => r.GetProperty("jobName").GetString() == Maintenance);
    }

    private static ActivityEvent NewEvent(Guid userId, DateTime at) => new()
    {
        UserId = userId, DedupeKey = $"test:{Guid.NewGuid():N}", CreatedAt = at, UpdatedAt = at
    };

    private async Task<Guid> AddRunAsync(string job, DateTime startedAt, JobRunStatus status)
    {
        var run = new JobRun { JobName = job, StartedAtUtc = startedAt, Status = status };
        await _factory.WithDbAsync(db => { db.JobRuns.Add(run); return db.SaveChangesAsync(); });
        return run.Id;
    }

    private Task SetNormalizedNameAsync(Guid userId, string name) => _factory.WithDbAsync(db =>
        db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(s => s.SetProperty(u => u.NormalizedUserName, name)));

    private Task ScheduleDeletionAsync(Guid userId, DateTime due) => _factory.WithDbAsync(async db =>
    {
        var record = await db.UserPrivacyCompliances.FirstOrDefaultAsync(c => c.UserId == userId);
        if (record is null) db.UserPrivacyCompliances.Add(record = new UserPrivacyCompliance { UserId = userId });
        record.ScheduledAnonymizationAtUtc = due;
        return await db.SaveChangesAsync();
    });
}
