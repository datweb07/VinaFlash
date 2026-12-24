using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Services;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class AccountSafetyIntegrationTests : IClassFixture<VinaFlashApiFactory>, IClassFixture<HardenedApiFactory>
{
    private readonly VinaFlashApiFactory _factory;
    private readonly HardenedApiFactory _hardened;

    public AccountSafetyIntegrationTests(VinaFlashApiFactory factory, HardenedApiFactory hardened)
    {
        _factory = factory;
        _hardened = hardened;
    }

    private async Task<TestAccount> CreateChildAsync()
    {
        var child = await _factory.CreateAccountAsync();
        var response = await child.Client.PutAsJsonAsync("/api/privacy/consents",
            new UpdateConsentsRequest(DateTime.UtcNow.Year - 12, true, false, false, false));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return child;
    }

    // ---------- Dưới 16 tuổi ----------

    [Theory]
    [InlineData("GET", "/api/friends")]
    [InlineData("GET", "/api/friends/requests")]
    [InlineData("GET", "/api/friends/search?q=learner")]
    [InlineData("GET", "/api/feed")]
    [InlineData("GET", "/api/friends/gifts/inbox")]
    [InlineData("GET", "/api/friends/streaks")]
    [InlineData("GET", "/api/friends/quests")]
    [InlineData("POST", "/api/ai-tutor/sessions")]
    public async Task Child_CannotUseSocialOrAi(string method, string path)
    {
        var child = await CreateChildAsync();
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST") request.Content = JsonContent.Create(new { scenarioCode = "cafe_order" });

        var response = await child.Client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().Contain("AGE_RESTRICTED");
    }

    [Fact]
    public async Task Child_CanStillLearn_Block_AndReport()
    {
        var child = await CreateChildAsync();
        var other = await _factory.CreateAccountAsync();
        (await child.Client.GetAsync("/api/courses")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await child.Client.PostAsync($"/api/friends/{other.Id}/block", null)).IsSuccessStatusCode.Should().BeTrue();
        (await child.Client.PostAsJsonAsync("/api/friends/reports", new CreateUserReportRequest(other.Id, (ReportReason)0, "test")))
            .IsSuccessStatusCode.Should().BeTrue();
    }

    [Fact]
    public async Task Adult_CannotReachChild_EvenWithTheExactId()
    {
        var adult = await _factory.CreateAccountAsync();
        var child = await CreateChildAsync();

        (await adult.Client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(child.Id)))
            .IsSuccessStatusCode.Should().BeFalse();
        (await _factory.WithDbAsync(db => db.Friendships.AnyAsync(f => f.UserAId == child.Id || f.UserBId == child.Id)))
            .Should().BeFalse();
        (await adult.Client.PostAsync($"/api/friends/{child.Id}/follow", null)).IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task ExistingFriend_DisappearsAfterDeclaringUnder16()
    {
        var adult = await _factory.CreateAccountAsync();
        var child = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(db =>
        {
            db.Friendships.Add(new Friendship
            {
                UserAId = adult.Id, UserBId = child.Id, Status = FriendshipStatus.Accepted
            });
            return db.SaveChangesAsync();
        });
        (await adult.Client.GetStringAsync("/api/friends")).Should().Contain(child.Id.ToString());

        await child.Client.PutAsJsonAsync("/api/privacy/consents",
            new UpdateConsentsRequest(DateTime.UtcNow.Year - 12, true, false, false, false));

        (await adult.Client.GetStringAsync("/api/friends")).Should().NotContain(child.Id.ToString());
    }

    // ---------- Khóa có thời hạn ----------

    [Fact]
    public async Task SevenDayLock_BlocksLogin_AndCurrentToken_ThenExpires()
    {
        var user = await _factory.CreateAccountAsync();
        var reporter = await _factory.CreateAccountAsync();
        var admin = await _factory.CreateAccountAsync(admin: true);
        await reporter.Client.PostAsJsonAsync("/api/friends/reports", new CreateUserReportRequest(user.Id, (ReportReason)0, "vi phạm"));
        var reportId = await _factory.WithDbAsync(db => db.UserReports.Where(r => r.ReportedUserId == user.Id).Select(r => r.Id).SingleAsync());

        (await admin.Client.PostAsJsonAsync($"/api/admin/moderation/reports/{reportId}/resolve",
            new { resolutionStatus = 3, actionNote = "Khóa 7 ngày", lockReportedUser = true, lockDays = 7 }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await user.Client.GetAsync("/api/progress/summary")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var login = new LoginRequest(user.Email, TestAccounts.Password);
        (await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", login)).IsSuccessStatusCode.Should().BeFalse();

        await _factory.WithDbAsync(db => db.Users.Where(u => u.Id == user.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddMinutes(-1))));
        (await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", login)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ---------- Chuỗi ----------

    [Theory]
    [InlineData(1, 0, 6, 0)]  // học hôm qua: tăng bình thường
    [InlineData(2, 1, 6, 0)]  // bỏ một ngày, dùng khiên
    [InlineData(2, 0, 1, 0)]  // bỏ một ngày, không khiên: làm lại từ đầu
    [InlineData(3, 2, 1, 2)]  // bỏ hai ngày: đứt, không tốn khiên vô ích
    public async Task Practice_UpdatesStreakLikeLessons(int daysAgo, int freezes, int expectedStreak, int freezesLeft)
    {
        var user = await _factory.CreateAccountAsync();
        await SetStreakAsync(user.Id, daysAgo, freezes);
        int shownBefore = await GetStreakAsync(user);
        shownBefore.Should().Be(expectedStreak - 1, "số hiển thị trước khi học phải khớp với kết quả sau khi học");

        var session = await (await user.Client.PostAsJsonAsync("/api/practice/session",
            new PracticeSessionRequest(PracticeMode.SmartDaily))).Content.ReadFromJsonAsync<PracticeSessionDto>();
        (await user.Client.PostAsJsonAsync("/api/practice/submit", new SubmitPracticeResultRequest(
            session!.SessionId, PracticeMode.SmartDaily, null, null, 5,
            session.Exercises.Select(e => new PracticeAnswerItemDto(e.ExerciseId, e.Skill, e.Topic, true)).ToList())))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await GetStreakAsync(user)).Should().Be(expectedStreak);
        (await _factory.WithDbAsync(db => db.UserInventoryItems.Where(i => i.UserId == user.Id).SumAsync(i => i.Quantity)))
            .Should().Be(freezesLeft);
    }

    private static async Task<int> GetStreakAsync(TestAccount user) =>
        (await user.Client.GetFromJsonAsync<JsonElement>("/api/progress/summary")).GetProperty("currentStreak").GetInt32();

    private Task SetStreakAsync(Guid userId, int daysAgo, int freezes) => _factory.WithDbAsync(async db =>
    {
        var today = new XpStreakCalculator().ResolveLocalDate(DateTime.UtcNow, "Asia/Ho_Chi_Minh");
        var stats = await db.UserProfileStats.FirstOrDefaultAsync(s => s.UserId == userId);
        if (stats is null) db.UserProfileStats.Add(stats = new UserProfileStats { UserId = userId });
        stats.CurrentStreak = stats.LongestStreak = 5;
        stats.LastStudyDateLocal = today.AddDays(-daysAgo);
        if (freezes > 0)
        {
            var item = await db.ShopItems.FirstAsync(i => i.Category == ShopItemCategory.StreakFreeze);
            db.UserInventoryItems.Add(new UserInventoryItem { UserId = userId, ShopItemId = item.Id, Quantity = freezes });
        }

        return await db.SaveChangesAsync();
    });

    // ---------- Tải ảnh, dữ liệu gốc ----------

    [Fact]
    public async Task Upload_IsRefusedClearly_WhenCloudStorageIsMissingOutsideDevelopment()
    {
        var admin = await _hardened.CreateAccountAsync(admin: true);
        var response = await admin.Client.PostAsJsonAsync("/api/admin/media/presign", new PresignMediaRequest("a.png", "image/png", 1000));
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("MEDIA_STORAGE_NOT_CONFIGURED");
        (await _hardened.WithDbAsync(db => db.MediaAssets.AnyAsync())).Should().BeFalse();
    }

    [Fact]
    public async Task Seed_RunsOnce_ThenSkipsUntilVersionChanges()
    {
        (await DatabaseInitializer.SeedIfChangedAsync(_hardened.Services)).Should().BeTrue();
        int courses = await _hardened.WithDbAsync(db => db.Courses.CountAsync());
        (await DatabaseInitializer.SeedIfChangedAsync(_hardened.Services)).Should().BeFalse();

        await _hardened.WithDbAsync(db => db.AppSettings.Where(s => s.Key == DatabaseInitializer.SeedVersionKey)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ValueJson, "0")));
        (await DatabaseInitializer.SeedIfChangedAsync(_hardened.Services)).Should().BeTrue();
        (await _hardened.WithDbAsync(db => db.Courses.CountAsync())).Should().Be(courses, "nạp lại không được nhân đôi dữ liệu");
    }
}
