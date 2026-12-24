using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using VinaFlash.Application.DTOs;
using VinaFlash.Infrastructure.Server.Persistence.Seed;

namespace VinaFlash.Tests.Integration;

public sealed class ContentAndProgressIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public ContentAndProgressIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"learner_{Guid.NewGuid():N}@vinaflash.vn";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", "Học Viên Test"));
        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    [Fact]
    public async Task SampleCourseSeed_ShouldServe2Units6Lessons48Exercises_WithETagCaching()
    {
        var client = await CreateAuthenticatedClientAsync();

        var courses = await client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses");
        courses.Should().NotBeNull();
        courses!.Should().HaveCount(1);
        courses[0].Title.Should().Be("Tiếng Anh cơ bản cho người Việt");
        courses[0].TotalUnits.Should().Be(8);
        courses[0].TotalLessons.Should().Be(15);

        var detail = await client.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{courses[0].Id}");
        detail.Should().NotBeNull();
        detail!.Units.Should().HaveCount(8);
        detail.Units.Sum(u => u.Lessons.Count).Should().Be(15);
        detail.Units.SelectMany(u => u.Lessons).Sum(l => l.ExerciseCount).Should().Be(72);

        // Bài 1 mở sẵn, Bài 2 bị khóa trước khi hoàn thành Bài 1
        var lesson1 = detail.Units[0].Lessons[0];
        var lesson2 = detail.Units[0].Lessons[1];
        lesson1.IsUnlocked.Should().BeTrue();
        lesson2.IsUnlocked.Should().BeFalse();

        // Kiểm tra ETag + 304 Not Modified trên bundle offline
        var bundleRes1 = await client.GetAsync($"/api/courses/{courses[0].Id}/bundle");
        bundleRes1.StatusCode.Should().Be(HttpStatusCode.OK);
        var etag = bundleRes1.Headers.ETag?.Tag;
        etag.Should().NotBeNullOrWhiteSpace();

        var req2 = new HttpRequestMessage(HttpMethod.Get, $"/api/courses/{courses[0].Id}/bundle");
        req2.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(etag!));
        var bundleRes2 = await client.SendAsync(req2);
        bundleRes2.StatusCode.Should().Be(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task PendingCourse_IsSeededButHiddenFromLearners()
    {
        var client = await CreateAuthenticatedClientAsync();

        var courses = await client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses");
        courses!.Should().NotContain(c => c.Title == "Tiếng Anh nền tảng");

        var draftLesson = Guid.Parse("31000000-0000-0000-0000-000000000101");
        (await client.GetAsync($"/api/lessons/{draftLesson}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SubmitLessonAttempt_ShouldAwardXpIdempotently_UnlockNextLessonAndAchievements()
    {
        var client = await CreateAuthenticatedClientAsync();

        var courses = await client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses");
        var detail = await client.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{courses![0].Id}");
        var lesson1 = detail!.Units[0].Lessons[0];

        var attemptId = Guid.NewGuid();
        var submitReq = new SubmitLessonAttemptRequest(
            AttemptId: attemptId,
            LessonId: lesson1.Id,
            TotalQuestions: 8,
            CorrectCount: 8,
            WrongCount: 0,
            DurationSeconds: 65);

        // Lần 1: ghi nhận attempt, cộng 24 XP (20 + 20% perfect bonus), streak = 1, mở khóa FIRST_LESSON & PERFECT_LESSON
        var res1 = await client.PostAsJsonAsync("/api/progress/attempts", submitReq);
        res1.StatusCode.Should().Be(HttpStatusCode.OK);
        var result1 = await res1.Content.ReadFromJsonAsync<LessonAttemptResultDto>();
        result1.Should().NotBeNull();
        result1!.IsDuplicate.Should().BeFalse();
        result1.IsPassed.Should().BeTrue();
        result1.XpAwarded.Should().Be(24);
        result1.TotalXp.Should().Be(24);
        result1.CurrentStreak.Should().Be(1);
        result1.NewlyUnlockedAchievements.Select(a => a.Code)
            .Should().Contain(["FIRST_LESSON", "PERFECT_LESSON"]);

        // Lần 2 (retry cùng AttemptId): idempotent, KHÔNG cộng trùng XP
        var res2 = await client.PostAsJsonAsync("/api/progress/attempts", submitReq);
        res2.StatusCode.Should().Be(HttpStatusCode.OK);
        var result2 = await res2.Content.ReadFromJsonAsync<LessonAttemptResultDto>();
        result2!.IsDuplicate.Should().BeTrue();
        result2.TotalXp.Should().Be(24);

        // Bài 2 đã được mở khóa sau khi hoàn thành Bài 1
        var detailAfter = await client.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{courses[0].Id}");
        detailAfter!.Units[0].Lessons[0].IsCompleted.Should().BeTrue();
        detailAfter.Units[0].Lessons[1].IsUnlocked.Should().BeTrue();

        // Bảng xếp hạng tuần có user hiện tại
        var leaderboard = await client.GetFromJsonAsync<WeeklyLeaderboardDto>("/api/leaderboard/weekly");
        leaderboard.Should().NotBeNull();
        leaderboard!.CurrentUserEntry.Should().NotBeNull();
        leaderboard.CurrentUserEntry!.WeeklyXp.Should().Be(24);
    }

    [Fact]
    public async Task SubmitAttempt_NonExistentLesson_ShouldReturn404()
    {
        var client = await CreateAuthenticatedClientAsync();

        var res = await client.PostAsJsonAsync("/api/progress/attempts", new SubmitLessonAttemptRequest(
            AttemptId: Guid.NewGuid(),
            LessonId: Guid.NewGuid(),
            TotalQuestions: 5,
            CorrectCount: 5,
            WrongCount: 0,
            DurationSeconds: 30));

        res.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SyncPushAndPull_ShouldSyncLessonAttemptsAndProfileStats()
    {
        var client = await CreateAuthenticatedClientAsync();
        var courses = await client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses");
        var detail = await client.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{courses![0].Id}");
        var lesson1 = detail!.Units[0].Lessons[0];

        var now = DateTime.UtcNow;
        var offlineAttempt = new SyncLessonAttemptDto(
            Id: Guid.NewGuid(),
            LessonId: lesson1.Id,
            TotalQuestions: 8,
            CorrectCount: 6,
            WrongCount: 2,
            DurationSeconds: 90,
            XpAwarded: 9999, // Client cố tình gửi XP giả -> server phải tự tính lại!
            IsPassed: true,
            CompletedAt: now,
            CreatedAt: now,
            UpdatedAt: now,
            IsDeleted: false);

        var pushRes = await client.PostAsJsonAsync("/api/sync/push", new SyncPushRequest(
            Decks: [],
            Cards: [],
            ReviewLogs: [],
            LessonAttempts: [offlineAttempt]));
        pushRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var pushBody = await pushRes.Content.ReadFromJsonAsync<SyncPushResponse>();
        pushBody!.LessonAttemptsInserted.Should().Be(1);

        var pullBody = await client.GetFromJsonAsync<SyncPullResponse>("/api/sync/pull");
        pullBody.Should().NotBeNull();
        pullBody!.LessonAttempts.Should().ContainSingle(a => a.Id == offlineAttempt.Id);
        // Server tự tính lại 6/8 * 20 = 15 XP, bỏ qua 9999 từ client!
        pullBody.LessonAttempts![0].XpAwarded.Should().Be(15);
        pullBody.ProfileStats.Should().NotBeNull();
        pullBody.ProfileStats!.TotalXp.Should().Be(15);
    }

    [Fact]
    public async Task AdminCliSeeder_ShouldCreateFirstAdminOnlyOnce()
    {
        var email = $"admin_{Guid.NewGuid():N}@vinaflash.vn";
        var (ok1, msg1) = await AdminCliSeeder.EnsureAdminUserAsync(_factory.Services, email, "AdminPass123", "Super Admin");
        ok1.Should().BeTrue();
        msg1.Should().NotBeNullOrWhiteSpace();

        // Lần gọi thứ 2 không được ghi đè / tạo thêm khi đã có Admin
        var (ok2, msg2) = await AdminCliSeeder.EnsureAdminUserAsync(_factory.Services, "second@vinaflash.vn", "AdminPass123", "Second");
        ok2.Should().BeTrue();
        msg2.Should().Contain("Bỏ qua");
    }

    [Fact]
    public async Task PlacementTest_HighScore_ShouldUnlockUnit2WithoutGrantingFakeXp()
    {
        var client = await CreateAuthenticatedClientAsync();

        var test = await client.GetFromJsonAsync<PlacementTestDto>("/api/placement-test");
        test.Should().NotBeNull();
        test!.Questions.Should().HaveCount(6);

        var submitRes = await client.PostAsJsonAsync("/api/progress/placement",
            new SubmitPlacementRequest(test.CourseId, 6, 5));
        submitRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await submitRes.Content.ReadFromJsonAsync<PlacementResultDto>();
        result!.UnlockedLessonsCount.Should().Be(3);

        var detail = await client.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{test.CourseId}");
        detail!.Units[1].Lessons[0].IsUnlocked.Should().BeTrue();

        var summary = await client.GetFromJsonAsync<UserProgressSummaryDto>("/api/progress/summary");
        summary!.TotalXp.Should().Be(0); // Chống gian lận XP qua placement test
        summary.HeartsEnabled.Should().BeFalse(); // Feature flag Hearts mặc định TẮT
    }
}
