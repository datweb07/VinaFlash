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
using VinaFlash.Infrastructure.Server.Persistence.Seed;

namespace VinaFlash.Tests.Integration;

public sealed class EventClaimsIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public EventClaimsIntegrationTests(VinaFlashApiFactory factory) => _factory = factory;

    private async Task<(HttpClient Client, Guid UserId)> UserAsync(bool admin = false)
    {
        var client = _factory.CreateClient();
        string email = $"claim_{Guid.NewGuid():N}@vinaflash.vn";
        var register = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "StrongPass123", "Claimer"));
        var auth = await register.Content.ReadFromJsonAsync<AuthResponse>();
        if (admin)
        {
            using var scope = _factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            await users.AddToRoleAsync((await users.FindByEmailAsync(email))!, AppRoles.Admin);
            auth = await (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "StrongPass123")))
                .Content.ReadFromJsonAsync<AuthResponse>();
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.User.Id);
    }

    private async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private static async Task<SeasonalEventDetailDto> XmasAsync(HttpClient client)
    {
        var overview = await client.GetFromJsonAsync<ActiveEventsOverviewDto>("/api/events/active");
        return overview!.Details!.Single(d => d.Summary.Code == "xmas_winter_2026");
    }

    private Task<int> GiveAsync(Guid userId, Guid eventId, int amount, int lessons = 0) => WithDbAsync(db =>
    {
        db.UserEventProgresses.Add(new UserEventProgress
        {
            UserId = userId, SeasonalEventId = eventId, EarnedCurrencyTotal = amount,
            CurrentCurrencyBalance = amount, LessonsCompletedInEvent = lessons
        });
        return db.SaveChangesAsync();
    });

    [Fact]
    public async Task ConcurrentTierClaims_ShouldRewardOnlyOnce()
    {
        var (client, userId) = await UserAsync();
        var xmas = await XmasAsync(client);
        await GiveAsync(userId, xmas.Summary.EventId, 15);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => client.PostAsync($"/api/events/{xmas.Summary.EventId}/tiers/1/claim", null)));
        var claims = await Task.WhenAll(responses.Select(r => r.Content.ReadFromJsonAsync<ClaimEventRewardResponseDto>()));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        claims.Count(c => !c!.IsAlreadyClaimed).Should().Be(1);
        claims.Should().OnlyContain(c => c!.CoinsAwarded == 30, "gửi lại phải trả đúng kết quả cũ");
        var paid = await WithDbAsync(db => db.WalletTransactions.CountAsync(t => t.UserId == userId && t.Reason == WalletTransactionReason.EventReward));
        paid.Should().Be(1);
    }

    [Fact]
    public async Task RepeatedPurchaseKey_ShouldChargeOnce()
    {
        var (client, userId) = await UserAsync();
        var xmas = await XmasAsync(client);
        await GiveAsync(userId, xmas.Summary.EventId, 100);
        var item = xmas.ShopItems.Single(i => i.Code == "xmas_coin_pack");
        var request = new PurchaseEventShopItemRequest(item.ShopItemId, "same-key");
        string url = $"/api/events/{xmas.Summary.EventId}/shop/purchase";

        var first = await (await client.PostAsJsonAsync(url, request)).Content.ReadFromJsonAsync<PurchaseEventShopItemResponseDto>();
        var again = await (await client.PostAsJsonAsync(url, request)).Content.ReadFromJsonAsync<PurchaseEventShopItemResponseDto>();

        first!.IsAlreadyProcessed.Should().BeFalse();
        again!.IsAlreadyProcessed.Should().BeTrue();
        again.NewEventCurrencyBalance.Should().Be(first.NewEventCurrencyBalance).And.Be(85);
        (await XmasAsync(client)).Summary.CurrentCurrencyBalance.Should().Be(85);
    }

    [Fact]
    public async Task MissingRewardItem_ShouldFailAndKeepTheCurrency()
    {
        var (client, userId) = await UserAsync();
        var xmas = await XmasAsync(client);
        await GiveAsync(userId, xmas.Summary.EventId, 50);
        var broken = new EventShopItem
        {
            SeasonalEventId = xmas.Summary.EventId, Code = "broken_item", Name = "Hỏng", CostEventCurrency = 10,
            RewardKind = EventRewardKind.AvatarPart, RewardAmount = 1, RewardItemCode = "khong_ton_tai"
        };
        await WithDbAsync(db => { db.EventShopItems.Add(broken); return db.SaveChangesAsync(); });
        try
        {
            var response = await client.PostAsJsonAsync($"/api/events/{xmas.Summary.EventId}/shop/purchase",
                new PurchaseEventShopItemRequest(broken.Id, "broken-key"));

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await XmasAsync(client)).Summary.CurrentCurrencyBalance.Should().Be(50);
        }
        finally
        {
            await WithDbAsync(db => { db.EventShopItems.Remove(broken); return db.SaveChangesAsync(); });
        }
    }

    [Fact]
    public async Task AllFiveRewardKinds_ShouldReachTheAccount()
    {
        var (client, userId) = await UserAsync();
        var xmas = await XmasAsync(client);
        await GiveAsync(userId, xmas.Summary.EventId, 500);

        foreach (var tier in xmas.RewardTiers)
        {
            (await client.PostAsync($"/api/events/{xmas.Summary.EventId}/tiers/{tier.TierOrder}/claim", null))
                .StatusCode.Should().Be(HttpStatusCode.OK, tier.Title);
        }

        var title = xmas.ShopItems.Single(i => i.RewardKind == EventRewardKind.Title);
        (await client.PostAsJsonAsync($"/api/events/{xmas.Summary.EventId}/shop/purchase",
            new PurchaseEventShopItemRequest(title.ShopItemId, "title-key"))).StatusCode.Should().Be(HttpStatusCode.OK);

        var owned = await WithDbAsync(db => db.UserInventoryItems.Where(i => i.UserId == userId)
            .Join(db.ShopItems, i => i.ShopItemId, s => s.Id, (_, s) => s.Code).ToListAsync());
        owned.Should().Contain(["streak_freeze", "event_hat_santa", "event_title_snow"]);
    }

    [Fact]
    public async Task DailyGift_ShouldNeedTodaysLessonsAndOpenOncePerDay()
    {
        var (client, userId) = await UserAsync();
        var xmas = await XmasAsync(client);
        string url = $"/api/events/{xmas.Summary.EventId}/daily-gifts/1/claim";

        (await client.PostAsync(url, null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var lessonId = await WithDbAsync(db => db.Lessons.Select(l => l.Id).FirstAsync());
        await WithDbAsync(db =>
        {
            db.LessonAttempts.Add(new LessonAttempt
            {
                UserId = userId, LessonId = lessonId, TotalQuestions = 5, CorrectCount = 5, IsPassed = true, CompletedAt = DateTime.UtcNow
            });
            return db.SaveChangesAsync();
        });

        var first = await (await client.PostAsync(url, null)).Content.ReadFromJsonAsync<ClaimEventRewardResponseDto>();
        var again = await (await client.PostAsync(url, null)).Content.ReadFromJsonAsync<ClaimEventRewardResponseDto>();

        first!.EventCurrencyAwarded.Should().Be(5);
        again!.IsAlreadyClaimed.Should().BeTrue();
        (await XmasAsync(client)).Summary.CurrentCurrencyBalance.Should().Be(5);
    }

    [Fact]
    public async Task StaleProgressWrite_ShouldBeRejected()
    {
        var (client, userId) = await UserAsync();
        var xmas = await XmasAsync(client);
        await GiveAsync(userId, xmas.Summary.EventId, 10);

        using var first = _factory.Services.CreateScope();
        using var second = _factory.Services.CreateScope();
        var a = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var b = second.ServiceProvider.GetRequiredService<AppDbContext>();
        var mine = await a.UserEventProgresses.SingleAsync(p => p.UserId == userId);
        var theirs = await b.UserEventProgresses.SingleAsync(p => p.UserId == userId);

        (mine.CurrentCurrencyBalance, mine.Version) = (20, mine.Version + 1);
        await a.SaveChangesAsync();
        (theirs.CurrentCurrencyBalance, theirs.Version) = (0, theirs.Version + 1);

        await FluentActions.Awaiting(() => b.SaveChangesAsync()).Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task AfterGracePeriod_LeftoverRewardsShouldBeGrantedOnce()
    {
        var (client, userId) = await UserAsync();
        var ended = new SeasonalEvent
        {
            Code = $"ended_{Guid.NewGuid():N}", Name = "Đã qua", Status = SeasonalEventStatus.Active,
            StartsAtUtc = DateTime.UtcNow.AddDays(-20), EndsAtUtc = DateTime.UtcNow.AddDays(-4),
            CurrencyCode = "token", CurrencyName = "Xu lễ"
        };
        ended.RewardTiers.Add(new EventRewardTier
        {
            TierOrder = 1, RequiredCurrency = 10, Title = "Mốc", RewardKind = EventRewardKind.Coins, RewardAmount = 30
        });
        await WithDbAsync(db => { db.SeasonalEvents.Add(ended); return db.SaveChangesAsync(); });
        await GiveAsync(userId, ended.Id, 10);

        await client.GetAsync("/api/events/active");
        await client.GetAsync("/api/events/active");

        var paid = await WithDbAsync(db => db.WalletTransactions.CountAsync(t => t.UserId == userId));
        paid.Should().Be(1);
        var notes = await WithDbAsync(db => db.NotificationLogs.CountAsync(n => n.UserId == userId && n.Category == NotificationCategory.SeasonalEvent && n.DedupeKey == null));
        notes.Should().Be(1);
    }

    [Fact]
    public async Task AdminCreatedEvent_ShouldBePlayableToTheEnd_AndLockedWhileRunning()
    {
        var (admin, _) = await UserAsync(admin: true);
        var (learner, userId) = await UserAsync();
        var request = new AdminUpsertSeasonalEventRequest(
            $"web_{Guid.NewGuid():N}", "Sự kiện từ web", "Thử", DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddDays(3),
            "Asia/Ho_Chi_Minh", 1, SeasonalEventStatus.Scheduled, "token", "Xu lễ", "", "Lễ hội", "Học là có quà",
            "#B91C1C", "#4ADE80", "#FEF2F2", "#1F2937", "none", "default",
            [new("t1", "Một bài", "Học 1 bài", EventTaskRuleType.LessonsCompleted, 1, 10)],
            [new(1, 10, "Mốc 1", EventRewardKind.Gems, 2, null)],
            [new(1, 1, 5)],
            [new("s1", "Túi xu", "", 5, 1, EventRewardKind.Coins, 20, null)]);

        var created = await admin.PostAsJsonAsync("/api/admin/events", request);
        created.StatusCode.Should().Be(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var summary = (await created.Content.ReadFromJsonAsync<SeasonalEventSummaryDto>())!;
        string url = $"/api/events/{summary.EventId}";

        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISeasonalEventService>()
                .RecordActivityForActiveEventsAsync(userId, lessonsDelta: 1);
        }

        var detail = (await learner.GetFromJsonAsync<SeasonalEventDetailDto>(url))!;
        (await learner.PostAsync($"{url}/tasks/{detail.Tasks[0].TaskId}/claim", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await learner.PostAsync($"{url}/tiers/1/claim", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await learner.PostAsJsonAsync($"{url}/shop/purchase",
            new PurchaseEventShopItemRequest(detail.ShopItems[0].ShopItemId, "k1"))).StatusCode.Should().Be(HttpStatusCode.OK);

        var config = (await admin.GetFromJsonAsync<AdminEventConfigDto>($"/api/admin/events/{summary.EventId}"))!;
        config.IsRunning.Should().BeTrue();
        var changed = config.Config with { RewardTiers = [new(1, 999, "Mốc 1", EventRewardKind.Gems, 2, null)] };
        (await admin.PutAsJsonAsync($"/api/admin/events/{summary.EventId}", changed)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var renamed = config.Config with { Name = "Tên mới" };
        var update = await admin.PutAsJsonAsync($"/api/admin/events/{summary.EventId}", renamed);
        update.StatusCode.Should().Be(HttpStatusCode.OK, await update.Content.ReadAsStringAsync());

        // Gỡ để không ảnh hưởng test khác trong cùng database
        await admin.PostAsJsonAsync($"/api/admin/events/{summary.EventId}/emergency-toggle", new { disabled = true });
    }

    [Theory]
    [InlineData("2027-01-04T00:00", "2027-01-02T20:00")] // hết ngày 03/01: nhắc tối 02 chứ không nhắc nửa đêm
    [InlineData("2027-02-12T15:00", "2027-02-11T15:00")]
    [InlineData("2027-02-12T23:00", "2027-02-11T20:00")]
    public void ReminderTime_ShouldBeAboutADayBeforeAndNeverAtNight(string ends, string expected)
    {
        var offset = TimeSpan.FromHours(7);
        SeasonalEventPolicy.ReminderTime(new DateTimeOffset(DateTime.Parse(ends), offset))
            .Should().Be(new DateTimeOffset(DateTime.Parse(expected), offset));
    }

    [Theory]
    [InlineData("xmas")]
    [InlineData("tet")]
    public void TwoLessonsADay_ShouldReachTheLastTierAroundSeventyPercent(string which)
    {
        var plan = which == "xmas" ? SeasonalEventSeeder.Xmas : SeasonalEventSeeder.Tet;
        int perDay = 2 * SeasonalEventPolicy.LessonDrop + plan.DailyGifts.Where(g => g.RequiredLessons <= 2).Sum(g => g.CurrencyReward);
        int tasks = plan.Tasks.Sum(t => t.CurrencyReward);
        int last = plan.Tiers.Max(t => t.RequiredCurrency);

        int day = Enumerable.Range(1, plan.Days).First(d => d * perDay + tasks >= last);

        ((double)day / plan.Days).Should().BeInRange(0.6, 0.8);
    }
}
