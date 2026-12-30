using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

/// <summary>Các lỗi tìm được khi rà trang quản trị trước 1.10: quyền, duyệt bài, nhập khóa học, báo cáo, thông báo.</summary>
public sealed class AdminFlowTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public AdminFlowTests(VinaFlashApiFactory factory) => _factory = factory;

    private async Task<(HttpClient Client, Guid Id)> UserAsync(bool admin)
    {
        var client = _factory.CreateClient();
        string email = $"flow_{Guid.NewGuid():N}@vinaflash.vn";
        var auth = await (await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "StrongPass123", "Người Thử"))).Content.ReadFromJsonAsync<AuthResponse>();
        if (admin)
        {
            using var scope = _factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            await users.AddToRoleAsync((await users.FindByIdAsync(auth!.User.Id.ToString()))!, AppRoles.Admin);
            auth = await (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "StrongPass123"))).Content.ReadFromJsonAsync<AuthResponse>();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.User.Id);
    }

    private async Task<T> DbAsync<T>(Func<AppDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString();

    [Fact]
    public async Task DemotedAdmin_LosesAccessAtOnce_AndKeepsOneRole()
    {
        var (boss, _) = await UserAsync(admin: true);
        var (other, otherId) = await UserAsync(admin: true);
        (await other.GetAsync("/api/admin/settings")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await boss.PutAsJsonAsync($"/api/admin/users/{otherId}/role", new { role = AppRoles.User, reason = "thử hạ quyền" })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await other.GetAsync("/api/admin/settings")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var roles = await DbAsync(db => (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == otherId select r.Name).ToListAsync());
        roles.Should().Equal(AppRoles.User);
    }

    [Fact]
    public async Task Review_RefusesPublishedAndEmptyLessons()
    {
        var (author, _) = await UserAsync(admin: true);
        var (reviewer, _) = await UserAsync(admin: true);
        var (openId, emptyId) = await DbAsync(async db =>
        {
            var unit = await db.Units.FirstAsync();
            var open = new Lesson { UnitId = unit.Id, Title = "Bài đang mở", Status = ContentStatus.Published, SortOrder = 201 };
            var empty = new Lesson { UnitId = unit.Id, Title = "Bài trống", Status = ContentStatus.Draft, SortOrder = 202 };
            db.Lessons.AddRange(open, empty);
            await db.SaveChangesAsync();
            return (open.Id, empty.Id);
        });

        var refused = await author.PostAsync($"/api/admin/workflow/lessons/{openId}/submit-review", null);
        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await TitleAsync(refused)).Should().Be("LESSON_NOT_DRAFT");
        (await DbAsync(db => db.Lessons.Where(l => l.Id == openId).Select(l => l.Status).SingleAsync())).Should().Be(ContentStatus.Published);

        (await author.PostAsync($"/api/admin/workflow/lessons/{emptyId}/submit-review", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        var empty = await reviewer.PostAsync($"/api/admin/workflow/lessons/{emptyId}/approve-publish", null);
        empty.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await TitleAsync(empty)).Should().Be("EMPTY_LESSON");
    }

    [Theory]
    [InlineData("""{"slug":"SLUG","title":"Khóa","level":"A1","sortOrder":1,"units":[{"sortOrder":1,"lessons":[]}]}""")]
    [InlineData("""{"slug":"SLUG","title":"Khóa","level":"A1","sortOrder":1,"units":[null]}""")]
    [InlineData("""{"slug":"SLUG","title":"Khóa","level":"A1","sortOrder":1,"units":[{"title":"Chương","sortOrder":1,"lessons":[{"sortOrder":1,"xpReward":20,"exercises":[]}]}]}""")]
    [InlineData("""{"slug":"SLUG","title":"Khóa","level":"A1","sortOrder":1,"units":[{"title":"Chương","sortOrder":1,"lessons":[{"title":"Bài","sortOrder":1,"xpReward":20,"exercises":[{"type":0,"sortOrder":1,"payloadJson":"{}"}]}]}]}""")]
    public async Task BrokenCourseFile_IsRefused_NotCrashed(string json)
    {
        var (admin, _) = await UserAsync(admin: true);
        string slug = $"khoa-{Guid.NewGuid():N}";
        var response = await admin.PostAsync("/api/admin/courses/import", new StringContent(json.Replace("SLUG", slug), System.Text.Encoding.UTF8, "application/json"));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await DbAsync(db => db.Courses.AnyAsync(c => c.Slug == slug))).Should().BeFalse();
    }

    [Fact]
    public async Task ReportLock_ShowsInLockedFilter_AndNeverHitsAnAdmin()
    {
        var (admin, adminId) = await UserAsync(admin: true);
        var (_, learnerId) = await UserAsync(admin: false);
        var (onLearner, onAdmin) = await DbAsync(async db =>
        {
            var a = new UserReport { ReporterUserId = adminId, ReportedUserId = learnerId, Reason = ReportReason.Spam };
            var b = new UserReport { ReporterUserId = learnerId, ReportedUserId = adminId, Reason = ReportReason.Spam };
            db.UserReports.AddRange(a, b);
            await db.SaveChangesAsync();
            return (a.Id, b.Id);
        });
        object body = new { resolutionStatus = 3, actionNote = "thử khóa tạm", lockReportedUser = true, lockDays = 7 };

        (await admin.PostAsJsonAsync($"/api/admin/moderation/reports/{onAdmin}/resolve", body)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.GetAsync("/api/admin/settings")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await admin.PostAsJsonAsync($"/api/admin/moderation/reports/{onLearner}/resolve", body)).StatusCode.Should().Be(HttpStatusCode.OK);
        async Task<bool> ListedAsync(bool locked) => (await admin.GetStringAsync($"/api/admin/users?isLocked={locked}&pageSize=100")).Contains(learnerId.ToString());
        (await ListedAsync(true)).Should().BeTrue();
        (await ListedAsync(false)).Should().BeFalse();
    }

    [Fact]
    public async Task Campaign_CanBeCancelledBeforeSending_AndNeverScheduledInThePast()
    {
        var (admin, _) = await UserAsync(admin: true);
        Task<HttpResponseMessage> Write(DateTime? at) => admin.PostAsJsonAsync("/api/admin/campaigns", new { title = "Tin thử", body = "Nội dung", audienceSegment = "All", scheduledAtUtc = at });

        (await Write(DateTime.UtcNow.AddHours(-1))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var created = await Write(DateTime.UtcNow.AddDays(1));
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        string id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

        (await admin.PostAsync($"/api/admin/campaigns/{id}/cancel", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.PostAsync($"/api/admin/campaigns/{id}/cancel", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.PostAsync($"/api/admin/campaigns/{id}/send", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task HardLessons_AndCoinTotals_AreAddedUpInTheDatabase()
    {
        var (admin, _) = await UserAsync(admin: true);
        var (_, learnerId) = await UserAsync(admin: false);
        var lessonId = await DbAsync(async db =>
        {
            var lesson = new Lesson { UnitId = (await db.Units.FirstAsync()).Id, Title = "Bài rất khó", Status = ContentStatus.Published, SortOrder = 301 };
            db.Lessons.Add(lesson);
            foreach (int right in new[] { 0, 1 })
            {
                db.LessonAttempts.Add(new LessonAttempt { UserId = learnerId, LessonId = lesson.Id, CorrectCount = right, TotalQuestions = 3, IsPassed = false, CompletedAt = DateTime.UtcNow });
            }
            await db.SaveChangesAsync();
            return lesson.Id;
        });

        var hard = await admin.GetFromJsonAsync<JsonElement>("/api/admin/analytics/hard-lessons");
        var row = hard.EnumerateArray().Single(x => x.GetProperty("lessonId").GetGuid() == lessonId);
        row.GetProperty("lessonTitle").GetString().Should().Be("Bài rất khó");
        row.GetProperty("totalAttempts").GetInt32().Should().Be(2);
        row.GetProperty("averageAccuracyPercent").GetDouble().Should().Be(16.7);

        async Task<(long In, long Out)> CoinsAsync()
        {
            var d = await admin.GetFromJsonAsync<JsonElement>("/api/admin/economy/dashboard");
            return (d.GetProperty("coinsIssued").GetInt64(), d.GetProperty("coinsSpent").GetInt64());
        }
        var before = await CoinsAsync();
        foreach (int amount in new[] { 50, -20 })
        {
            (await admin.PostAsJsonAsync("/api/admin/economy/adjust", new { userId = learnerId, currency = 0, deltaAmount = amount, reason = "thử cộng trừ" })).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        var after = await CoinsAsync();
        (after.In - before.In, after.Out - before.Out).Should().Be((50, 20));
        (await admin.PostAsJsonAsync("/api/admin/economy/adjust", new { userId = learnerId, currency = 0, deltaAmount = int.MinValue, reason = "số quá lớn" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
