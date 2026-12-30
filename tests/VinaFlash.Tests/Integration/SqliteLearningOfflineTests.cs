using FluentAssertions;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Services;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Repositories;

namespace VinaFlash.Tests.Integration;

public sealed class SqliteLearningOfflineTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"vinaflash_learn_{Guid.NewGuid():N}.db3");
    private LocalDbContext _dbContext = null!;
    private SqliteDeckRepository _deckRepo = null!;
    private SqliteCardRepository _cardRepo = null!;
    private SqliteLearningRepository _sut = null!;

    public Task InitializeAsync()
    {
        var clock = new SystemDateTimeProvider();
        _dbContext = new LocalDbContext(new LocalDatabaseOptions(_dbPath));
        _deckRepo = new SqliteDeckRepository(_dbContext, clock);
        _cardRepo = new SqliteCardRepository(_dbContext, clock);
        _sut = new SqliteLearningRepository(
            _dbContext, _deckRepo, _cardRepo, new XpStreakCalculator(), clock);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }

    [Fact]
    public async Task OfflineLearningFlow_SeedCompleteLessonUnlockNextAndBridgeVocabulary_ShouldWorkWithoutNetwork()
    {
        // 1. Seed tự động từ sample-course-vi.json khi offline hoàn toàn
        var courses = await _sut.GetCoursesAsync();
        courses.Should().HaveCount(1);
        courses[0].TotalUnits.Should().Be(8);
        courses[0].TotalLessons.Should().Be(15);

        var detail = await _sut.GetCourseDetailAsync(courses[0].Id);
        detail.Should().NotBeNull();
        var lesson1 = detail!.Units[0].Lessons[0];
        var lesson2 = detail.Units[0].Lessons[1];
        lesson1.IsUnlocked.Should().BeTrue();
        lesson2.IsUnlocked.Should().BeFalse();

        // 2. Lấy chi tiết 8 bài tập + 4 từ vựng của Bài 1
        var lessonDetail = await _sut.GetLessonDetailAsync(lesson1.Id);
        lessonDetail.Should().NotBeNull();
        lessonDetail!.Exercises.Should().HaveCount(8);
        lessonDetail.Vocabulary.Should().HaveCount(4);

        // 3. Hoàn thành Bài 1 offline -> ghi nhận XP, Streak, hàng đợi chờ đồng bộ và mở khóa Bài 2
        var saveResult = await _sut.RecordAttemptLocallyAsync(lesson1.Id, 8, 8, 0, 50, missedExerciseIds: [lessonDetail.Exercises[0].Id, lessonDetail.Exercises[2].Id]);
        (await _sut.GetUnsyncedAttemptsAsync()).Single().MissedExerciseIds.Should().Equal(lessonDetail.Exercises[0].Id, lessonDetail.Exercises[2].Id);
        saveResult.IsPassed.Should().BeTrue();
        saveResult.ProvisionalXpAwarded.Should().Be(24);
        saveResult.UpdatedStats.TotalXp.Should().Be(24);
        saveResult.UpdatedStats.CurrentStreak.Should().Be(1);
        saveResult.UpdatedStats.UnsyncedAttemptsCount.Should().Be(1);

        var detailAfter = await _sut.GetCourseDetailAsync(courses[0].Id);
        detailAfter!.Units[0].Lessons[0].IsCompleted.Should().BeTrue();
        detailAfter.Units[0].Lessons[1].IsUnlocked.Should().BeTrue();

        // 4. Cầu nối từ vựng -> thêm vào bộ thẻ "Từ vựng đã học" (SM-2) không trùng lặp
        int added1 = await _sut.AddVocabularyToLearnedDeckAsync(lessonDetail.Vocabulary);
        added1.Should().Be(4);

        int added2 = await _sut.AddVocabularyToLearnedDeckAsync(lessonDetail.Vocabulary);
        added2.Should().Be(0);

        // 5. Đánh dấu đã sync
        await _sut.MarkAttemptsSyncedAsync([saveResult.AttemptId]);
        (await _sut.GetUnsyncedAttemptsAsync()).Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, 0, 7)]
    [InlineData(2, 0, 0)]
    [InlineData(2, 1, 7)]
    [InlineData(3, 1, 0)]
    public async Task ProfileStats_ShowEffectiveStreak_FromLastSync(int daysAgo, int freezes, int expected)
    {
        var today = new XpStreakCalculator().ResolveLocalDate(DateTime.UtcNow, "Asia/Ho_Chi_Minh");
        await _sut.ApplyRemoteProfileStatsAsync(new VinaFlash.Application.DTOs.SyncUserProfileStatsDto(
            100, 7, 7, 20, "Asia/Ho_Chi_Minh", today.AddDays(-daysAgo), 5, DateTime.UtcNow, freezes));

        (await _sut.GetProfileStatsAsync()).CurrentStreak.Should().Be(expected);
    }
}
