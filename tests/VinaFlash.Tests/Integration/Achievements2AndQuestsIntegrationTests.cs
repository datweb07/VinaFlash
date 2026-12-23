using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Quests;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class Achievements2AndQuestsIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public Achievements2AndQuestsIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"quest_{Guid.NewGuid():N}@vinaflash.vn";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", "Học Viên Nhiệm Vụ"));
        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.User.Id);
    }

    [Fact]
    public async Task CompletePerfectLesson_ShouldUnlockMedalEmitActivityEventAndAllowSingleClaim()
    {
        var (client, userId) = await CreateAuthenticatedClientAsync();

        var courses = await client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses");
        var detail = await client.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{courses![0].Id}");
        var lesson1 = detail!.Units[0].Lessons[0];

        // 1. Hoàn thành Bài 1 với 100% chính xác -> 24 XP -> đạt DAILY_XP_20, DAILY_LESSON_1 và MEDAL_PERFECT_STREAK (Đồng)
        var attemptRes = await client.PostAsJsonAsync("/api/progress/attempts", new SubmitLessonAttemptRequest(
            Guid.NewGuid(), lesson1.Id, 8, 8, 0, 40));
        attemptRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Kiểm tra Thành tích 2.0 + Huân chương
        var achs = await client.GetFromJsonAsync<List<Achievement2Dto>>("/api/achievements/v2");
        var perfectMedal = achs!.Single(a => a.Code == "MEDAL_PERFECT_STREAK");
        perfectMedal.IsUnlocked.Should().BeTrue();
        perfectMedal.AchievedTier.Should().Be(MedalTier.Bronze);
        perfectMedal.CanClaim.Should().BeTrue();

        // Xác nhận ActivityEvent đã tự động sinh ra cho Feed (GĐ8)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            int eventCount = await db.ActivityEvents.CountAsync(e => e.UserId == userId);
            eventCount.Should().BeGreaterThan(0);
        }

        // 3. Claim Huân chương lần 1 -> nhận 40 Xu + 15 Kim cương
        var claim1Res = await client.PostAsync($"/api/achievements/{perfectMedal.Id}/claim", null);
        claim1Res.StatusCode.Should().Be(HttpStatusCode.OK);
        var claim1 = await claim1Res.Content.ReadFromJsonAsync<ClaimRewardResponseDto>();
        claim1!.IsAlreadyClaimed.Should().BeFalse();
        claim1.CoinsAwarded.Should().Be(40);
        claim1.GemsAwarded.Should().Be(15);

        int coinsAfterClaim1 = claim1.Wallet.Coins;
        int gemsAfterClaim1 = claim1.Wallet.Gems;

        // 4. Claim lại lần 2 -> idempotent, KHÔNG trao thêm tiền
        var claim2Res = await client.PostAsync($"/api/achievements/{perfectMedal.Id}/claim", null);
        claim2Res.StatusCode.Should().Be(HttpStatusCode.OK);
        var claim2 = await claim2Res.Content.ReadFromJsonAsync<ClaimRewardResponseDto>();
        claim2!.IsAlreadyClaimed.Should().BeTrue();
        claim2.CoinsAwarded.Should().Be(0);
        claim2.GemsAwarded.Should().Be(0);
        claim2.Wallet.Coins.Should().Be(coinsAfterClaim1);
        claim2.Wallet.Gems.Should().Be(gemsAfterClaim1);

        // 5. Kiểm tra Nhiệm vụ Ngày / Tuần / Tháng
        var quests = await client.GetFromJsonAsync<List<QuestProgressDto>>("/api/quests");
        quests.Should().HaveCount(6);
        var dailyXp = quests!.Single(q => q.Code == "DAILY_XP_20");
        dailyXp.CanClaim.Should().BeTrue();

        var qClaim1 = await (await client.PostAsync($"/api/quests/{dailyXp.QuestId}/claim", null))
            .Content.ReadFromJsonAsync<ClaimRewardResponseDto>();
        qClaim1!.IsAlreadyClaimed.Should().BeFalse();
        qClaim1.CoinsAwarded.Should().Be(15);

        var qClaim2 = await (await client.PostAsync($"/api/quests/{dailyXp.QuestId}/claim", null))
            .Content.ReadFromJsonAsync<ClaimRewardResponseDto>();
        qClaim2!.IsAlreadyClaimed.Should().BeTrue();
        qClaim2.CoinsAwarded.Should().Be(0);

        // 6. Cố Claim nhiệm vụ tháng chưa đạt -> 400 Bad Request
        var monthlyXp = quests.Single(q => q.Code == "MONTHLY_XP_300");
        var notReadyRes = await client.PostAsync($"/api/quests/{monthlyXp.QuestId}/claim", null);
        notReadyRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
