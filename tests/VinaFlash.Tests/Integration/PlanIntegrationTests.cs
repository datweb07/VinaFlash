using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Payments;
using VinaFlash.Application.Plans;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class PlanIntegrationTests : IClassFixture<EnergyApiFactory>, IAsyncLifetime
{
    private const string BothOnSale = """{"sellPro":true,"sellMax":true}""";
    private readonly EnergyApiFactory _factory;
    private readonly HttpClient _sepay;

    public PlanIntegrationTests(EnergyApiFactory factory)
    {
        _factory = factory;
        _sepay = factory.CreateClient();
    }

    public async Task InitializeAsync()
    {
        _factory.Clock.Offset = TimeSpan.Zero;
        await _factory.SetAsync(PlanRules.SettingKey, BothOnSale);
        await _factory.SetAsync("ai.tutor.enabled", "true");
    }

    public Task DisposeAsync()
    {
        _factory.Clock.Offset = TimeSpan.Zero;
        return Task.CompletedTask;
    }

    private static async Task<PlanCatalogDto> CatalogAsync(TestAccount a) => (await a.Client.GetFromJsonAsync<PlanCatalogDto>("/api/plans"))!;

    private static async Task<Entitlements> MineAsync(TestAccount a) => (await a.Client.GetFromJsonAsync<Entitlements>("/api/plans/mine"))!;

    private async Task<PaymentOrderDto> BuyAsync(TestAccount a, PlanTier tier, int days, bool pay = true)
    {
        var product = (await CatalogAsync(a)).Products.Single(p => p.Tier == tier && p.DurationDays == days);
        var response = await a.Client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest(product.Id, Guid.NewGuid().ToString("N")));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var order = (await response.Content.ReadFromJsonAsync<PaymentOrderDto>())!;
        if (pay) await _sepay.PayAsync(order.Code, order.AmountVnd);
        return order;
    }

    private static double DaysLeft(Entitlements e, DateTime now) => (e.EndsAtUtc!.Value - now).TotalDays;

    [Fact]
    public async Task ByDefault_NothingIsForSale()
    {
        await _factory.SetAsync(PlanRules.SettingKey, "{}");
        var a = await _factory.CreateAccountAsync();
        (await CatalogAsync(a)).Should().Match<PlanCatalogDto>(c => !c.Enabled && c.Products.Count == 0 && !c.TrialAvailable && c.Mine.Tier == PlanTier.Free);
        (await a.Client.PostAsync("/api/plans/trial", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        var plan = await _factory.WithDbAsync(db => db.TopUpPackages.FirstAsync(p => p.Kind == ProductKind.Plan));
        (await a.Client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest(plan.Id, "mua-chui-goi"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        // Gói thời gian không bao giờ lẫn vào mục nạp kim cương của app cũ
        (await a.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!.Packages.Should().OnlyContain(p => p.Gems > 0);
    }

    [Fact]
    public async Task Max_IsNotSoldWhenAiIsOff()
    {
        await _factory.SetAsync("ai.tutor.enabled", "false");
        var a = await _factory.CreateAccountAsync();
        (await CatalogAsync(a)).Products.Should().NotBeEmpty().And.OnlyContain(p => p.Tier == PlanTier.Pro);
    }

    [Fact]
    public async Task BuyingPro_OpensUnlimitedEnergy_OnceEvenIfTheBankRepeatsItself()
    {
        var a = await _factory.CreateLearnerAsync(0);
        var order = await BuyAsync(a, PlanTier.Pro, 30);
        await _sepay.PayAsync(order.Code, order.AmountVnd);

        var mine = await MineAsync(a);
        mine.Should().Match<Entitlements>(e => e.Tier == PlanTier.Pro && e.UnlimitedEnergy && !e.AiChat && e.StreakRepairsLeft == 1);
        DaysLeft(mine, DateTime.UtcNow).Should().BeApproximately(30, 0.01);
        var energy = (await a.Client.GetFromJsonAsync<EnergyDto>("/api/energy"))!;
        energy.Unlimited.Should().Be(UnlimitedReason.Plan);
        _factory.Mail.Subjects.Should().Contain(s => s.Contains(order.Code) && s.Contains("Pro 1 tháng"));

        _factory.Clock.Offset = TimeSpan.FromDays(30.01);
        (await MineAsync(a)).Tier.Should().Be(PlanTier.Free, "hết hạn thì về miễn phí, không gia hạn");
        (await a.Client.GetFromJsonAsync<EnergyDto>("/api/energy"))!.Should().Match<EnergyDto>(e => !e.IsUnlimited && e.Balance == 30);
    }

    [Fact]
    public async Task TwoOrdersPaidAtTheSameTime_AddUp()
    {
        var a = await _factory.CreateAccountAsync();
        var one = await BuyAsync(a, PlanTier.Pro, 30, pay: false);
        var two = await BuyAsync(a, PlanTier.Pro, 30, pay: false);
        await Task.WhenAll(_sepay.PayAsync(one.Code, one.AmountVnd), _factory.CreateClient().PayAsync(two.Code, two.AmountVnd));
        DaysLeft(await MineAsync(a), DateTime.UtcNow).Should().BeApproximately(60, 0.01);
    }

    [Fact]
    public async Task UpgradeQuote_IsExactlyWhatHappensAfterPaying_AndRefundReturnsTheRest()
    {
        var a = await _factory.CreateAccountAsync();
        var admin = await _factory.CreateAccountAsync(admin: true);
        await BuyAsync(a, PlanTier.Pro, 30);
        var max = (await CatalogAsync(a)).Products.Single(p => p.Tier == PlanTier.Max && p.DurationDays == 30);
        var quote = (await a.Client.GetFromJsonAsync<PlanQuoteDto>($"/api/plans/{max.Id}/quote"))!;
        quote.Should().Match<PlanQuoteDto>(q => q.ConvertedFromDays == 30 && q.ConvertedToDays == 15);
        (await MineAsync(a)).Tier.Should().Be(PlanTier.Pro, "xem trước không được đổi gì");

        var order = await BuyAsync(a, PlanTier.Max, 30);
        var mine = await MineAsync(a);
        mine.Should().Match<Entitlements>(e => e.Tier == PlanTier.Max && e.AiChat && e.AiTurnsPerDay == 20 && e.StreakRepairsLeft == 2);
        mine.EndsAtUtc.Should().BeCloseTo(quote.EndsAtUtc, TimeSpan.FromMinutes(1));

        var refund = await admin.Client.PostAsJsonAsync($"/api/admin/payments/orders/{order.Id}/refund", new AdminPaymentsController.RefundRequest("Người dùng xin hoàn", true));
        refund.StatusCode.Should().Be(HttpStatusCode.OK, await refund.Content.ReadAsStringAsync());
        // Phần Pro đã đổi vẫn là của người dùng
        DaysLeft(await MineAsync(a), DateTime.UtcNow).Should().BeApproximately(30 * 49.0 / 99, 0.05);
    }

    [Fact]
    public async Task Trial_OnceOnly_NoCard_AndNotForChildren()
    {
        var a = await _factory.CreateAccountAsync();
        (await CatalogAsync(a)).TrialAvailable.Should().BeTrue();
        var tries = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => a.Client.PostAsync("/api/plans/trial", null)));
        tries.Count(r => r.IsSuccessStatusCode).Should().Be(1);
        var mine = await MineAsync(a);
        mine.Should().Match<Entitlements>(e => e.Tier == PlanTier.Pro && e.IsTrial);
        DaysLeft(mine, DateTime.UtcNow).Should().BeApproximately(7, 0.01);
        _factory.Clock.Offset = TimeSpan.FromDays(8);
        (await CatalogAsync(a)).TrialAvailable.Should().BeFalse();
        _factory.Clock.Offset = TimeSpan.Zero;

        var child = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(async db =>
        {
            var row = await db.UserPrivacyCompliances.FirstOrDefaultAsync(c => c.UserId == child.Id);
            if (row is null) db.UserPrivacyCompliances.Add(row = new UserPrivacyCompliance { UserId = child.Id });
            row.BirthYear = DateTime.UtcNow.Year - 12;
            return await db.SaveChangesAsync();
        });
        (await CatalogAsync(child)).Should().Match<PlanCatalogDto>(c => c.AgeRestricted && !c.TrialAvailable && c.Products.Count == 0);
        (await child.Client.PostAsync("/api/plans/trial", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task StreakRepair_WorksOncePerMonthForPro_AndNeverForFree()
    {
        var a = await _factory.CreateLearnerAsync();
        var admin = await _factory.CreateAccountAsync(admin: true);
        async Task BreakAsync() => await _factory.WithDbAsync(async db =>
        {
            var stats = await db.UserProfileStats.FirstOrDefaultAsync(s => s.UserId == a.Id);
            if (stats is null) db.UserProfileStats.Add(stats = new UserProfileStats { UserId = a.Id });
            (stats.CurrentStreak, stats.LongestStreak) = (12, 12);
            stats.LastStudyDateLocal = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(-3);
            return await db.SaveChangesAsync();
        });
        await BreakAsync();
        (await a.Client.PostAsync("/api/plans/streak-repair", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var grant = new AdminPlansController.GrantPlanRequest(PlanTier.Pro, 10, "Tặng để thử", Guid.NewGuid());
        for (int i = 0; i < 2; i++) (await admin.Client.PostAsJsonAsync($"/api/admin/plans/users/{a.Id}/grant", grant)).StatusCode.Should().Be(HttpStatusCode.OK);
        DaysLeft(await MineAsync(a), DateTime.UtcNow).Should().BeApproximately(10, 0.01);
        (await a.Client.GetFromJsonAsync<StreakRepairDto>("/api/plans/streak-repair")).Should().Be(new StreakRepairDto(0, 1, 12));

        var fixedNow = await a.Client.PostAsync("/api/plans/streak-repair", null);
        fixedNow.StatusCode.Should().Be(HttpStatusCode.OK, await fixedNow.Content.ReadAsStringAsync());
        (await a.Client.GetFromJsonAsync<StreakRepairDto>("/api/plans/streak-repair"))!.Streak.Should().Be(12);
        (await _factory.WithDbAsync(db => db.StreakFreezeUsages.CountAsync(u => u.UserId == a.Id))).Should().Be(2);
        await BreakAsync();
        (await a.Client.PostAsync("/api/plans/streak-repair", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await admin.Client.PostAsJsonAsync($"/api/admin/plans/users/{a.Id}/revoke", new AdminPlansController.ReasonRequest("Thu hồi thử"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await MineAsync(a)).Tier.Should().Be(PlanTier.Free);
        (await _factory.WithDbAsync(db => db.AuditLogs.CountAsync(l => l.EntityId == a.Id.ToString() && (l.Action == "PLAN_GRANT" || l.Action == "PLAN_REVOKE")))).Should().Be(3);
    }

    [Fact]
    public async Task ExpiryReminders_SevenDaysAndOneDay_EachOnce_AndNotWhenRenewed()
    {
        var a = await _factory.CreateAccountAsync();
        var renewed = await _factory.CreateAccountAsync();
        await BuyAsync(a, PlanTier.Pro, 30);
        await BuyAsync(renewed, PlanTier.Pro, 30);
        await BuyAsync(renewed, PlanTier.Pro, 30);
        async Task<int> RunAsync(double day)
        {
            _factory.Clock.Offset = TimeSpan.FromDays(day);
            using var scope = _factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IPlanService>().SendExpiryRemindersAsync();
            return await _factory.WithDbAsync(db => db.NotificationLogs.CountAsync(l => l.UserId == a.Id));
        }

        (await RunAsync(20)).Should().Be(0);
        (await RunAsync(24)).Should().Be(1);
        (await RunAsync(25)).Should().Be(1);
        (await RunAsync(29.5)).Should().Be(2);
        (await RunAsync(29.7)).Should().Be(2);
        (await _factory.WithDbAsync(db => db.NotificationLogs.CountAsync(l => l.UserId == renewed.Id))).Should().Be(0);
    }

    [Fact]
    public async Task Admin_CanChangeRulesAndSeeNumbers_ButMustGiveAReason()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var settings = (await admin.Client.GetFromJsonAsync<AdminPlansController.PlanSettings>("/api/admin/plans/settings"))!;
        settings.Should().Match<AdminPlansController.PlanSettings>(s => s.ProOnSale && s.MaxOnSale && s.MaxBlockedReason == null);
        (await admin.Client.PutAsJsonAsync("/api/admin/plans/settings/energy", new AdminPlansController.SaveEnergyRequest(EnergyRules.Default, ""))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PutAsJsonAsync("/api/admin/plans/settings/energy", new AdminPlansController.SaveEnergyRequest(EnergyRules.Default with { LessonCost = 500 }, "Thử số vô lý")))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.Client.GetFromJsonAsync<AdminPlansController.PlanSettings>("/api/admin/plans/settings"))!.Energy.LessonCost.Should().Be(30);
        await _factory.SetAsync(EnergyRules.SettingKey, "{}");

        (await admin.Client.GetFromJsonAsync<AdminPlansController.EnergyInsight>("/api/admin/plans/energy-insight"))!.Days.Should().HaveCount(14);
        (await admin.Client.GetAsync("/api/admin/plans/holders?expiring=true")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.Client.GetFromJsonAsync<AdminPlansController.PlanHolderPage>("/api/admin/plans/holders"))!.Total.Should().BeGreaterThanOrEqualTo(0);
    }
}
