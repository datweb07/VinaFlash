using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Events;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class SeasonalEventsIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public SeasonalEventsIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateUserAsync(bool isAdmin = false)
    {
        var client = _factory.CreateClient();
        string email = $"event_{Guid.NewGuid():N}@vinaflash.vn";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", isAdmin ? "Admin Event" : "Learner Event"));
        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();

        if (isAdmin)
        {
            using var scope = _factory.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await userManager.FindByEmailAsync(email);
            await userManager.AddToRoleAsync(user!, AppRoles.Admin);

            // Re-login để JWT chứa role Admin
            var loginRes = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "StrongPass123"));
            auth = await loginRes.Content.ReadFromJsonAsync<AuthResponse>();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.User.Id);
    }

    [Fact]
    public async Task ActiveEvent_ShouldAllowClaimingTaskTierAndEventShop_AndRetainRewards()
    {
        var (client, userId) = await CreateUserAsync();

        var active = await client.GetFromJsonAsync<ActiveEventsOverviewDto>("/api/events/active");
        active.Should().NotBeNull();
        active!.ActiveEvents.Should().Contain(e => e.Code == "xmas_winter_2026");

        var xmas = active.ActiveEvents.First(e => e.Code == "xmas_winter_2026");

        // Ghi nhận hoàn thành 1 bài học (50 XP, hoàn hảo) -> tự động rớt +5 Bông Tuyết & mở khóa nhiệm vụ
        using (var scope = _factory.Services.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ISeasonalEventService>();
            await svc.RecordActivityForActiveEventsAsync(userId, lessonsDelta: 1, xpDelta: 50, perfectLessonsDelta: 1);
        }

        var detail = await client.GetFromJsonAsync<SeasonalEventDetailDto>($"/api/events/{xmas.EventId}");
        detail!.Summary.EarnedCurrencyTotal.Should().Be(5);
        var task1 = detail.Tasks.First(t => t.Code == "xmas_lesson_1");
        task1.IsCompleted.Should().BeTrue();

        // Nhận thưởng nhiệm vụ -> +15 Bông Tuyết (Tổng 20 Bông Tuyết -> mở khóa Mốc 1 yêu cầu 15)
        var claimTaskRes = await client.PostAsync($"/api/events/{xmas.EventId}/tasks/{task1.TaskId}/claim", null);
        claimTaskRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var taskClaim = await claimTaskRes.Content.ReadFromJsonAsync<ClaimEventRewardResponseDto>();
        taskClaim!.EventCurrencyAwarded.Should().Be(15);
        taskClaim.NewEventCurrencyBalance.Should().Be(20);

        // Nhận thưởng Mốc 1 -> +30 Xu
        var claimTierRes = await client.PostAsync($"/api/events/{xmas.EventId}/tiers/1/claim", null);
        claimTierRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var tierClaim = await claimTierRes.Content.ReadFromJsonAsync<ClaimEventRewardResponseDto>();
        tierClaim!.CoinsAwarded.Should().Be(30);
        tierClaim.Wallet.Coins.Should().Be(30);

        // Đổi Túi Xu Giáng Sinh (giá 15 Bông Tuyết -> nhận +25 Xu, còn lại 5 Bông Tuyết)
        var coinPack = detail.ShopItems.First(i => i.Code == "xmas_coin_pack");
        var buyRes = await client.PostAsJsonAsync($"/api/events/{xmas.EventId}/shop/purchase",
            new PurchaseEventShopItemRequest(coinPack.ShopItemId, $"buy_{Guid.NewGuid():N}"));
        buyRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var bought = await buyRes.Content.ReadFromJsonAsync<PurchaseEventShopItemResponseDto>();
        bought!.CoinsAwarded.Should().Be(25);
        bought.NewEventCurrencyBalance.Should().Be(5);
        bought.Wallet.Coins.Should().Be(55);
    }

    [Fact]
    public async Task ExpiredEvent_AndEmergencyKillSwitch_ShouldHideEventAndBlockClaims()
    {
        var (adminClient, _) = await CreateUserAsync(isAdmin: true);
        var (userClient, _) = await CreateUserAsync();

        // 1. Admin cố tạo theme không đạt WCAG AA (#FFF59D) -> 400 BadRequest
        var badTheme = new AdminUpsertSeasonalEventRequest(
            Code: $"bad_{Guid.NewGuid():N}"[..16],
            Name: "Bad Contrast", Description: "Test",
            StartsAtUtc: DateTime.UtcNow.AddDays(-1), EndsAtUtc: DateTime.UtcNow.AddDays(5),
            TimeZoneId: "Asia/Ho_Chi_Minh", Priority: 10, Status: SeasonalEventStatus.Active,
            CurrencyCode: "star", CurrencyName: "Sao", CurrencyEmoji: "⭐",
            BannerTitle: "Test", BannerSubtitle: "Test",
            AccentHexLight: "#FFF59D", AccentHexDark: "#58CC02",
            SurfaceTintHexLight: "#EAF8F0", SurfaceTintHexDark: "#1B2E24",
            MascotHatKey: "none", SoundThemeKey: "default");

        (await adminClient.PostAsJsonAsync("/api/admin/events", badTheme)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 2. Tạo sự kiện đã hết hạn -> user không thể xem chi tiết hoặc nhận thưởng
        var expiredCode = $"expired_{Guid.NewGuid():N}"[..18];
        var expiredReq = badTheme with
        {
            Code = expiredCode,
            Name = "Sự kiện đã hết hạn",
            StartsAtUtc = DateTime.UtcNow.AddDays(-10),
            EndsAtUtc = DateTime.UtcNow.AddDays(-4), // quá cả 72 giờ nhận thưởng
            AccentHexLight = "#B91C1C"
        };
        var createExpired = await adminClient.PostAsJsonAsync("/api/admin/events", expiredReq);
        createExpired.StatusCode.Should().Be(HttpStatusCode.Created);
        var expiredEv = await createExpired.Content.ReadFromJsonAsync<SeasonalEventSummaryDto>();

        (await userClient.GetAsync($"/api/events/{expiredEv!.EventId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await userClient.PostAsync($"/api/events/{expiredEv.EventId}/tiers/1/claim", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3. Tạo sự kiện chồng nhau có Priority cao hơn (99) -> lập tức trở thành PrimaryTheme
        var highPriorityCode = $"tet_high_{Guid.NewGuid():N}"[..18];
        var highReq = badTheme with
        {
            Code = highPriorityCode,
            Name = "Tết Ưu Tiên Cao",
            StartsAtUtc = DateTime.UtcNow.AddHours(-1),
            EndsAtUtc = DateTime.UtcNow.AddDays(3),
            Priority = 99,
            AccentHexLight = "#B91C1C"
        };
        var createHigh = await adminClient.PostAsJsonAsync("/api/admin/events", highReq);
        createHigh.StatusCode.Should().Be(HttpStatusCode.Created);
        var highEv = await createHigh.Content.ReadFromJsonAsync<SeasonalEventSummaryDto>();

        var activeBeforeKill = await userClient.GetFromJsonAsync<ActiveEventsOverviewDto>("/api/events/active");
        activeBeforeKill!.PrimaryTheme.EventCode.Should().Be(highPriorityCode);

        // 4. Admin bấm tắt khẩn cấp -> ẩn ngay khỏi ActiveEvents
        var killRes = await adminClient.PostAsJsonAsync($"/api/admin/events/{highEv!.EventId}/emergency-toggle", new { disabled = true });
        killRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var activeAfterKill = await userClient.GetFromJsonAsync<ActiveEventsOverviewDto>("/api/events/active");
        activeAfterKill!.ActiveEvents.Should().NotContain(e => e.EventId == highEv.EventId);
    }
}
