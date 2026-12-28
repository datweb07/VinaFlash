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

    /// <summary>Hai người dùng chung một máy: không ai thấy hay nhận dữ liệu của người kia, và không ai mất gì.</summary>
    [Fact]
    public async Task SecondAccountOnSameDevice_NeverMixesWithTheFirst()
    {
        var clock = new SystemDateTimeProvider();
        var decks = new SqliteDeckRepository(_dbContext, clock);
        var cards = new SqliteCardRepository(_dbContext, clock);
        var logs = new SqliteReviewLogRepository(_dbContext);
        var learning = new SqliteLearningRepository(_dbContext, decks, cards, new XpStreakCalculator(), clock);
        var course = (await learning.GetCoursesAsync())[0];
        var lesson = (await learning.GetCourseDetailAsync(course.Id))!.Units[0].Lessons[0];

        async Task<LocalSyncService> SignInAsync(TestAccount account)
        {
            var tokens = new MemoryTokenStorage(account.Auth);
            var sync = new LocalSyncService(_dbContext, decks, cards, logs, learning, new VinaFlashApiClient(account.Client, tokens, clock), tokens);
            (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();
            return sync;
        }

        async Task<string[]> DecksAsync() => [.. (await decks.GetAllAsync()).Select(d => d.Name).Order()];
        Task<int> ServerAttemptsAsync(TestAccount account) => _factory.WithDbAsync(db => db.LessonAttempts.CountAsync(a => a.UserId == account.Id));

        var first = await _factory.CreateAccountAsync();
        await SignInAsync(first);
        await decks.AddAsync(new VinaFlash.Domain.Entities.Deck { Name = "Bộ thẻ của An" });
        // Chưa kịp đồng bộ thì người khác đăng nhập
        await learning.RecordAttemptLocallyAsync(lesson.Id, 8, 8, 0, 50);
        var before = await DecksAsync();

        var second = await _factory.CreateAccountAsync();
        await SignInAsync(second);
        (await DecksAsync()).Should().NotContain("Bộ thẻ của An");
        (await learning.GetProfileStatsAsync()).TotalXp.Should().Be(0);
        (await ServerAttemptsAsync(second)).Should().Be(0, "bài của người trước không được cộng cho người sau");
        (await learning.GetCourseDetailAsync(course.Id))!.Units.Should().NotBeEmpty("nội dung khóa học vẫn dùng chung");

        await SignInAsync(first);
        (await DecksAsync()).Should().Contain(before);
        (await ServerAttemptsAsync(first)).Should().Be(1, "bài chưa đồng bộ của người trước vẫn còn và được gửi đi");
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

    [Theory]
    [InlineData(0, true, 0)]
    [InlineData(3, true, 1)]
    [InlineData(5, true, 3)]
    [InlineData(6, true, 3)]
    [InlineData(0, false, 0)]
    [InlineData(3, false, 0)]
    [InlineData(5, false, 0)]
    [InlineData(6, false, 0)]
    public async Task Placement_SkipsLessons_WithoutCountingThemAsLearned(int correct, bool skipAhead, int skipped)
    {
        var (learning, sync, account) = await SignInAsync(_dbContext, beforeSync: async guest =>
        {
            // Làm bài kiểm tra lúc còn là khách
            var course = (await guest.GetCoursesAsync())[0];
            await guest.ApplyPlacementAsync(new SubmitPlacementRequest(course.Id, 6, correct, skipAhead));
            await AssertRoadAsync(guest, skipped);
        });

        // Đăng nhập sau
        (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();
        (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();
        await AssertRoadAsync(learning, skipped);
        (await learning.GetPendingPlacementAsync()).Should().BeNull();
        var server = await _factory.WithDbAsync(async db => (
            Attempts: await db.LessonAttempts.CountAsync(a => a.UserId == account.Id),
            Skips: await db.PlacementSkips.CountAsync(a => a.UserId == account.Id)));
        server.Should().Be((0, skipped));

        // Máy thứ hai của cùng tài khoản, rồi đổi ý ở máy thứ hai
        var path2 = _dbPath + ".2";
        await using (var db2 = new LocalDbContext(new LocalDatabaseOptions(path2)))
        {
            var (second, sync2, _) = await SignInAsync(db2, account);
            (await sync2.SyncNowAsync()).IsSuccess.Should().BeTrue();
            await AssertRoadAsync(second, skipped);
            await second.ApplyPlacementAsync(new SubmitPlacementRequest((await second.GetCoursesAsync())[0].Id, 6, correct, SkipAhead: false));
            (await sync2.SyncNowAsync()).IsSuccess.Should().BeTrue();
        }

        File.Delete(path2);
        (await sync.SyncNowAsync()).IsSuccess.Should().BeTrue();
        await AssertRoadAsync(learning, 0);
    }

    [Fact]
    public async Task FirstLesson_CompletesOnlyItself_AndSkippedLessonStillEarnsXp()
    {
        var (learning, _, _) = await SignInAsync(_dbContext);
        var course = (await learning.GetCoursesAsync())[0];
        var first = (await learning.GetCourseDetailAsync(course.Id))!.Units[0].Lessons[0];
        await learning.ApplyPlacementAsync(new SubmitPlacementRequest(course.Id, 6, 6));
        (await learning.RecordAttemptLocallyAsync(first.Id, 8, 8, 0, 60)).ProvisionalXpAwarded.Should().BeGreaterThan(0);

        var road = (await learning.GetCourseDetailAsync(course.Id))!.Units.SelectMany(u => u.Lessons).ToList();
        road.Where(l => l.IsCompleted).Should().ContainSingle().Which.Id.Should().Be(first.Id);
        road.Count(l => l.IsSkipped).Should().Be(2);
    }

    [Fact]
    public async Task OldFakeAttempts_OnDevice_BecomeSkips_AndRealCappedAttemptsStay()
    {
        var (learning, _, _) = await SignInAsync(_dbContext);
        var course = (await learning.GetCoursesAsync())[0];
        var lessons = (await learning.GetCourseDetailAsync(course.Id))!.Units.SelectMany(u => u.Lessons).ToList();
        var now = DateTime.UtcNow;
        SyncLessonAttemptDto Row(Guid lesson, int xp, DateTime at) => new(Guid.NewGuid(), lesson, 6, 6, 0, 30, xp, true, at, at, at, false);

        // Hai bài giả từ máy chủ bản cũ; bài thứ ba học thật, lượt sau chạm trần XP trong ngày
        await learning.ApplyRemoteAttemptsAsync([Row(lessons[0].Id, 0, now), Row(lessons[1].Id, 0, now), Row(lessons[2].Id, 40, now.AddHours(-1)), Row(lessons[2].Id, 0, now)]);

        var road = (await learning.GetCourseDetailAsync(course.Id))!.Units.SelectMany(u => u.Lessons).ToList();
        road.Take(3).Select(l => (l.IsCompleted, l.IsSkipped)).Should().Equal((false, true), (false, true), (true, false));
        (await learning.GetCoursesAsync())[0].CompletedLessons.Should().Be(1);
    }

    [Fact]
    public async Task OldFakeAttempts_OnServer_AreMovedOnce()
    {
        var account = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(async db =>
        {
            if (!db.Database.IsNpgsql()) return 0; // câu lệnh chỉ viết cho PostgreSQL, CI chạy ở bước postgres-tests
            var lessons = await db.Lessons.OrderBy(l => l.Unit!.SortOrder).ThenBy(l => l.SortOrder).Select(l => l.Id).Take(3).ToListAsync();
            var now = DateTime.UtcNow;
            void Add(Guid lesson, int xp, DateTime at) => db.LessonAttempts.Add(new() { UserId = account.Id, LessonId = lesson, TotalQuestions = 6, CorrectCount = 6, DurationSeconds = 30, XpAwarded = xp, IsPassed = true, CompletedAt = at, CreatedAt = at, UpdatedAt = at });
            Add(lessons[0], 0, now);
            Add(lessons[1], 0, now);
            Add(lessons[2], 40, now.AddHours(-1));
            Add(lessons[2], 0, now);
            await db.SaveChangesAsync();
            for (int i = 0; i < 2; i++) await db.Database.ExecuteSqlRawAsync(VinaFlash.Infrastructure.Server.Persistence.Migrations.SeparatePlacementSkips.MoveFakeAttemptsSql);

            (await db.LessonAttempts.CountAsync(a => a.UserId == account.Id)).Should().Be(2);
            (await db.PlacementSkips.Where(s => s.UserId == account.Id).Select(s => s.LessonId).ToListAsync()).Should().BeEquivalentTo(lessons.Take(2));
            return 0;
        });
    }

    private static async Task AssertRoadAsync(ILocalLearningRepository learning, int skipped)
    {
        var course = (await learning.GetCoursesAsync())[0];
        course.CompletedLessons.Should().Be(0);
        var lessons = (await learning.GetCourseDetailAsync(course.Id))!.Units.SelectMany(u => u.Lessons).ToList();
        lessons.Should().OnlyContain(l => !l.IsCompleted);
        lessons.Select(l => l.IsSkipped).Should().Equal(lessons.Select((_, i) => i < skipped));
        lessons.Select(l => l.IsUnlocked).Should().Equal(lessons.Select((_, i) => i <= skipped));
        (await learning.GetProfileStatsAsync()).Should().Match<LocalProfileStatsDto>(s => s.TotalXp == 0 && s.CurrentStreak == 0);
    }

    private async Task<(SqliteLearningRepository Learning, LocalSyncService Sync, TestAccount Account)> SignInAsync(
        LocalDbContext database, TestAccount? account = null, Func<ILocalLearningRepository, Task>? beforeSync = null)
    {
        var clock = new SystemDateTimeProvider();
        var decks = new SqliteDeckRepository(database, clock);
        var cards = new SqliteCardRepository(database, clock);
        var learning = new SqliteLearningRepository(database, decks, cards, new XpStreakCalculator(), clock);
        if (beforeSync is not null) await beforeSync(learning);
        account ??= await _factory.CreateAccountAsync();
        var tokens = new MemoryTokenStorage(account.Auth);
        return (learning, new LocalSyncService(database, decks, cards, new SqliteReviewLogRepository(database), learning, new VinaFlashApiClient(account.Client, tokens, clock), tokens), account);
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
