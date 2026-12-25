using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Repositories;
using VinaFlash.Infrastructure.Local.Services;

namespace VinaFlash.Tests.Integration;

/// <summary>Học khi chưa đăng nhập rồi đăng ký: tiến độ được gộp vào tài khoản đúng một lần.</summary>
public sealed class GuestProgressMergeTests : IClassFixture<VinaFlashApiFactory>, IAsyncLifetime
{
    private readonly VinaFlashApiFactory _factory;
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"vinaflash_guest_{Guid.NewGuid():N}.db3");
    private LocalDbContext _dbContext = null!;

    public GuestProgressMergeTests(VinaFlashApiFactory factory) => _factory = factory;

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
    public async Task GuestLesson_IsMergedOnce_EvenWhenPushIsRepeated()
    {
        var clock = new SystemDateTimeProvider();
        var decks = new SqliteDeckRepository(_dbContext, clock);
        var cards = new SqliteCardRepository(_dbContext, clock);
        var logs = new SqliteReviewLogRepository(_dbContext);
        var learning = new SqliteLearningRepository(_dbContext, decks, cards, new XpStreakCalculator(), clock);

        // Khách học bài 1 của khóa đóng kèm app
        var course = (await learning.GetCoursesAsync())[0];
        var lesson = (await learning.GetCourseDetailAsync(course.Id))!.Units[0].Lessons[0];
        var guest = await learning.RecordAttemptLocallyAsync(lesson.Id, 8, 8, 0, 50);
        var attempts = await learning.GetUnsyncedAttemptsAsync();

        // Tạo tài khoản rồi đồng bộ
        var account = await _factory.CreateAccountAsync();
        var tokens = new MemoryTokenStorage(account.Auth);
        var api = new VinaFlashApiClient(account.Client, tokens, clock);
        var sync = new LocalSyncService(_dbContext, decks, cards, logs, learning, api, tokens);

        (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();

        async Task<(int Attempts, int Xp)> ServerAsync() => await _factory.WithDbAsync(async db => (
            await db.LessonAttempts.CountAsync(a => a.UserId == account.Id),
            (await db.UserProfileStats.SingleAsync(s => s.UserId == account.Id)).TotalXp));

        var first = await ServerAsync();
        first.Attempts.Should().Be(1, "máy chủ phải nhận bài học của khách, nếu không tiến độ bị mất");
        first.Xp.Should().BeGreaterThan(0);

        // Mất mạng sau khi máy chủ đã nhận: máy gửi lại cùng lượt học, rồi đồng bộ thêm lần nữa
        (await api.PushAsync(new SyncPushRequest([], [], [], attempts))).IsSuccess.Should().BeTrue();
        (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();

        (await ServerAsync()).Should().Be(first);
        (await learning.GetProfileStatsAsync()).TotalXp.Should().Be(Math.Max(guest.UpdatedStats.TotalXp, first.Xp));
    }

    [Theory]
    [InlineData(true, 10)]  // đăng ký mới: giữ mục tiêu chọn lúc làm khách
    [InlineData(false, 30)] // đăng nhập tài khoản cũ: theo tài khoản
    public async Task GuestDailyGoal_AfterSignIn(bool isNewAccount, int expected)
    {
        var clock = new SystemDateTimeProvider();
        var decks = new SqliteDeckRepository(_dbContext, clock);
        var cards = new SqliteCardRepository(_dbContext, clock);
        var logs = new SqliteReviewLogRepository(_dbContext);
        var learning = new SqliteLearningRepository(_dbContext, decks, cards, new XpStreakCalculator(), clock);
        await learning.UpdatePreferencesLocallyAsync(10, "Asia/Ho_Chi_Minh");

        var account = await _factory.CreateAccountAsync();
        var tokens = new MemoryTokenStorage(account.Auth);
        var api = new VinaFlashApiClient(account.Client, tokens, clock);
        var sync = new LocalSyncService(_dbContext, decks, cards, logs, learning, api, tokens);
        if (!isNewAccount)
        {
            (await api.UpdateLearningPreferencesAsync(new UpdateLearningPreferencesRequest(30, "Asia/Ho_Chi_Minh"))).IsSuccess.Should().BeTrue();
            await learning.ClearPendingPreferencesAsync();
        }


        (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();

        int server = await _factory.WithDbAsync(async db => (await db.UserProfileStats.SingleAsync(s => s.UserId == account.Id)).DailyGoalXp);
        server.Should().Be(expected);
        (await learning.GetProfileStatsAsync()).DailyGoalXp.Should().Be(expected);
        (await learning.GetPendingPreferencesAsync()).Should().BeNull();
    }

    [Fact]
    public async Task GuestPlacement_UnlocksLessons_WithoutXpOrStreak()
    {
        var clock = new SystemDateTimeProvider();
        var decks = new SqliteDeckRepository(_dbContext, clock);
        var cards = new SqliteCardRepository(_dbContext, clock);
        var logs = new SqliteReviewLogRepository(_dbContext);
        var learning = new SqliteLearningRepository(_dbContext, decks, cards, new XpStreakCalculator(), clock);
        var course = (await learning.GetCoursesAsync())[0];
        var lessons = (await learning.GetCourseDetailAsync(course.Id))!.Units.SelectMany(u => u.Lessons).ToList();

        await learning.UnlockByPlacementAsync(new SubmitPlacementRequest(course.Id, 6, 6), lessons.Take(3).Select(l => l.Id).ToList());

        (await learning.GetProfileStatsAsync()).Should().Match<LocalProfileStatsDto>(s => s.TotalXp == 0 && s.CurrentStreak == 0);
        (await learning.GetCourseDetailAsync(course.Id))!.Units.SelectMany(u => u.Lessons).Take(4).Should().OnlyContain(l => l.IsUnlocked);

        var account = await _factory.CreateAccountAsync();
        var tokens = new MemoryTokenStorage(account.Auth);
        var sync = new LocalSyncService(_dbContext, decks, cards, logs, learning, new VinaFlashApiClient(account.Client, tokens, clock), tokens);
        (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();
        (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();

        var server = await _factory.WithDbAsync(async db => (
            Passed: await db.LessonAttempts.CountAsync(a => a.UserId == account.Id && a.IsPassed),
            Xp: await db.UserProfileStats.Where(s => s.UserId == account.Id).SumAsync(s => s.TotalXp)));
        server.Should().Be((3, 0));
        (await learning.GetPendingPlacementAsync()).Should().BeNull();
    }

    private sealed class MemoryTokenStorage(AuthResponse auth) : ITokenStorageService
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
