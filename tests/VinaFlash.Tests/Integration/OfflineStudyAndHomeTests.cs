using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Repositories;
using VinaFlash.Infrastructure.Local.Services;

namespace VinaFlash.Tests.Integration;

public sealed class OfflineStudyAndHomeTests : IClassFixture<VinaFlashApiFactory>, IAsyncLifetime
{
    private readonly VinaFlashApiFactory _factory;
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"vinaflash_offline_{Guid.NewGuid():N}.db3");
    private LocalDbContext _dbContext = null!;

    public OfflineStudyAndHomeTests(VinaFlashApiFactory factory) => _factory = factory;

    public Task InitializeAsync()
    {
        _dbContext = new LocalDbContext(new LocalDatabaseOptions(_dbPath));
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }

    [Fact]
    public async Task LessonLearnedOfflineYesterday_SyncsToThatDay_WithoutDoubleXp()
    {
        var yesterday = new FixedClock(DateTime.UtcNow.AddDays(-1));
        var clock = new SystemDateTimeProvider();
        var decks = new SqliteDeckRepository(_dbContext, clock);
        var cards = new SqliteCardRepository(_dbContext, clock);
        var logs = new SqliteReviewLogRepository(_dbContext);
        var learning = new SqliteLearningRepository(_dbContext, decks, cards, new XpStreakCalculator(), yesterday);

        var account = await _factory.CreateAccountAsync();
        var tokens = new MemoryTokens(account.Auth);
        var online = new VinaFlashApiClient(account.Client, tokens, clock);
        var offline = new VinaFlashApiClient(new HttpClient(new NoNetwork()) { BaseAddress = new Uri("http://localhost") }, tokens, clock);

        // Tắt mạng: học trọn một bài, đồng bộ thất bại, bài vẫn còn trong hàng chờ
        var course = (await learning.GetCoursesAsync())[0];
        var lesson = (await learning.GetCourseDetailAsync(course.Id))!.Units[0].Lessons[0];
        var studied = await learning.RecordAttemptLocallyAsync(lesson.Id, 8, 8, 0, 50);
        (await new LocalSyncService(_dbContext, decks, cards, logs, learning, offline, tokens).SyncNowAsync()).IsSuccess.Should().BeFalse();
        (await learning.GetUnsyncedAttemptsAsync()).Should().HaveCount(1);
        studied.ProvisionalXpAwarded.Should().BeGreaterThan(0);

        // Có mạng lại (hôm sau)
        var sync = new LocalSyncService(_dbContext, decks, cards, logs, learning, online, tokens);
        (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();
        (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();

        var expectedDay = new XpStreakCalculator().ResolveLocalDate(yesterday.UtcNow, "Asia/Ho_Chi_Minh");
        var server = await _factory.WithDbAsync(async db => (
            Days: await db.DailyActivities.Where(d => d.UserId == account.Id).ToListAsync(),
            Stats: await db.UserProfileStats.SingleAsync(s => s.UserId == account.Id)));
        server.Days.Should().ContainSingle().Which.ActivityDateLocal.Should().Be(expectedDay, "bài học thuộc về ngày đã học, không phải ngày đồng bộ");
        server.Stats.TotalXp.Should().Be(studied.ProvisionalXpAwarded);
        server.Stats.LastStudyDateLocal.Should().Be(expectedDay);
        (await learning.GetProfileStatsAsync()).TotalXp.Should().Be(studied.ProvisionalXpAwarded);

        var calendar = await online.GetStreakCalendarAsync(expectedDay.Year, expectedDay.Month);
        calendar.Value!.StudyDays.Should().Equal(expectedDay);
    }

    [Fact]
    public async Task FreezeConsumed_IsRecordedForTheMissedDay_AndHomeReturnsTheNumbers()
    {
        var account = await _factory.CreateAccountAsync();
        var clock = new SystemDateTimeProvider();
        var api = new VinaFlashApiClient(account.Client, new MemoryTokens(account.Auth), clock);
        var today = new XpStreakCalculator().ResolveLocalDate(DateTime.UtcNow, "Asia/Ho_Chi_Minh");

        var lessonId = await _factory.WithDbAsync(async db =>
        {
            var shield = await db.ShopItems.FirstAsync(i => i.Category == ShopItemCategory.StreakFreeze);
            db.UserInventoryItems.Add(new UserInventoryItem { UserId = account.Id, ShopItemId = shield.Id, Quantity = 1 });
            db.UserProfileStats.Add(new UserProfileStats { UserId = account.Id, CurrentStreak = 3, LongestStreak = 3, LastStudyDateLocal = today.AddDays(-2) });
            await db.SaveChangesAsync();
            return (await db.Lessons.FirstAsync(l => l.Status == ContentStatus.Published)).Id;
        });

        var result = await api.SubmitLessonAttemptAsync(new SubmitLessonAttemptRequest(Guid.NewGuid(), lessonId, 4, 4, 0, 30));
        result.Value!.StreakFreezeUsed.Should().BeTrue();

        var missed = today.AddDays(-1);
        var calendar = await api.GetStreakCalendarAsync(missed.Year, missed.Month);
        calendar.Value!.FreezeDays.Should().Contain(missed);
        calendar.Value.CurrentStreak.Should().Be(4);

        var home = (await api.GetHomeAsync()).Value!;
        home.Streak.Should().Be(4);
        home.StudiedToday.Should().BeTrue();
        home.TodayXp.Should().Be(result.Value.XpAwarded);
        home.StreakFreezes.Should().Be(0);
        home.QuestsTotal.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task UnitChest_NeedsEveryLessonPassed_AndPaysOnce()
    {
        var account = await _factory.CreateAccountAsync();
        var api = new VinaFlashApiClient(account.Client, new MemoryTokens(account.Auth), new SystemDateTimeProvider());
        var (unitId, lessonIds) = await _factory.WithDbAsync(async db =>
        {
            var unit = await db.Units.Include(u => u.Lessons).Where(u => u.Status == ContentStatus.Published).OrderBy(u => u.SortOrder).FirstAsync();
            return (unit.Id, unit.Lessons.Where(l => l.Status == ContentStatus.Published).Select(l => l.Id).ToList());
        });

        var early = await api.OpenUnitChestAsync(unitId);
        early.IsSuccess.Should().BeFalse();

        foreach (var lesson in lessonIds)
        {
            (await api.SubmitLessonAttemptAsync(new SubmitLessonAttemptRequest(Guid.NewGuid(), lesson, 4, 4, 0, 30))).IsSuccess.Should().BeTrue();
        }

        var before = (await api.GetWalletAsync()).Value!;
        var first = (await api.OpenUnitChestAsync(unitId)).Value!;
        var again = (await api.OpenUnitChestAsync(unitId)).Value!;
        var after = (await api.GetWalletAsync()).Value!;

        first.AlreadyOpened.Should().BeFalse();
        again.AlreadyOpened.Should().BeTrue();
        (after.Coins - before.Coins).Should().Be(first.Coins);
        (after.Gems - before.Gems).Should().Be(first.Gems);
        (await api.GetHomeAsync()).Value!.OpenedChestUnitIds.Should().Equal(unitId);
    }

    [Fact]
    public async Task UnitReview_OnlyAsksQuestionsFromThatChapter()
    {
        var account = await _factory.CreateAccountAsync();
        var api = new VinaFlashApiClient(account.Client, new MemoryTokens(account.Auth), new SystemDateTimeProvider());
        var (unitId, exerciseIds) = await _factory.WithDbAsync(async db =>
        {
            var unit = await db.Units.Where(u => u.Status == ContentStatus.Published).OrderByDescending(u => u.SortOrder).FirstAsync();
            var ids = await db.Exercises.Where(e => e.Lesson!.UnitId == unit.Id).Select(e => e.Id).ToListAsync();
            return (unit.Id, ids);
        });

        var session = await api.BuildPracticeSessionAsync(new PracticeSessionRequest(PracticeMode.SmartDaily, UnitId: unitId));

        session.Value!.Exercises.Should().NotBeEmpty();
        session.Value.Exercises.Select(e => e.ExerciseId).Should().BeSubsetOf(exerciseIds);
    }

    [Fact]
    public async Task HomeAndCalendar_RequireSignIn()
    {
        var client = _factory.CreateClient();
        (await client.GetAsync("/api/home")).StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/progress/streak-calendar?year=2026&month=12")).StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
    }

    private sealed class FixedClock(DateTime now) : IDateTimeProvider
    {
        public DateTime UtcNow => now;
    }

    private sealed class NoNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            throw new HttpRequestException("offline");
    }

    private sealed class MemoryTokens(AuthResponse auth) : ITokenStorageService
    {
        private DateTime? _lastSync;

        public Task SaveSessionAsync(AuthResponse session) => Task.CompletedTask;
        public Task<string?> GetAccessTokenAsync() => Task.FromResult<string?>(auth.AccessToken);
        public Task<string?> GetRefreshTokenAsync() => Task.FromResult<string?>(auth.RefreshToken);
        public Task<DateTime?> GetAccessTokenExpiresAtAsync() => Task.FromResult<DateTime?>(auth.AccessTokenExpiresAt);
        public Task<UserProfileDto?> GetCachedUserAsync() => Task.FromResult<UserProfileDto?>(auth.User);
        public Task ClearSessionAsync() => Task.CompletedTask;
        public DateTime? GetLastSyncedAtUtc() => _lastSync;
        public void SetLastSyncedAtUtc(DateTime? utcTimestamp) => _lastSync = utcTimestamp;
        public string GetApiBaseUrl() => "http://localhost";
        public void SetApiBaseUrl(string baseUrl) { }
    }
}
