using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Api.Controllers;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Events;
using VinaFlash.Application.Feed;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Payments;
using VinaFlash.Application.Plans;
using VinaFlash.Application.Social;
using VinaFlash.Application.Speaking;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Features;

namespace VinaFlash.Tests.Integration;

/// <summary>Trang Tính năng: tắt cái nào thì đúng cái đó bị chặn, còn học, đồng bộ và tiền đã chuyển thì không bao giờ.</summary>
public sealed class FeatureSwitchIntegrationTests : IClassFixture<EnergyApiFactory>, IAsyncLifetime
{
    private const string Reason = "Thử công tắc";
    private readonly EnergyApiFactory _factory;
    private TestAccount _admin = null!;

    public FeatureSwitchIntegrationTests(EnergyApiFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        _factory.Clock.Offset = TimeSpan.Zero;
        await _factory.WithDbAsync(async db =>
        {
            db.AppSettings.RemoveRange(await db.AppSettings.IgnoreQueryFilters().Where(s => s.Key.StartsWith("feature.")).ToListAsync());
            return await db.SaveChangesAsync();
        });
        await _factory.SetAsync("ai.tutor.enabled", "true");
        await _factory.SetAsync("ai.tutor.emergency_disabled", "false");
        await _factory.SetAsync("notifications.fcm.enabled", "false");
        await _factory.SetAsync("heartsEnabled", "false");
        await _factory.SetAsync(EnergyRules.SettingKey, "{}");
        await _factory.SetAsync(SpeakingFeatureSettings.AppSettingKey, "{}");
        await _factory.SetAsync(PlanRules.SettingKey, """{"sellPro":true,"sellMax":true}""");
        _admin = await _factory.CreateAccountAsync(admin: true);
    }

    public Task DisposeAsync()
    {
        _factory.Clock.Offset = TimeSpan.Zero;
        return Task.CompletedTask;
    }

    private async Task<FeatureState> StateAsync(string code) =>
        (await _admin.Client.GetFromJsonAsync<AdminFeaturesController.FeatureList>("/api/admin/features"))!.Items.Single(f => f.Code == code);

    private Task<HttpResponseMessage> PutAsync(string code, object change) => _admin.Client.PutAsJsonAsync($"/api/admin/features/{code}", change);

    private async Task SwitchAsync(string code, bool on)
    {
        var response = await PutAsync(code, new { on, reason = Reason });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<ProblemDetails>())?.Title;

    private static async Task ShouldBeOffAsync(HttpResponseMessage response, string code)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, code);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        problem.Title.Should().Be(FeatureService.ErrorCode);
        problem.Detail.Should().Be(FeatureCatalog.Find(code)!.OffMessage);
    }

    private static Task<HttpResponseMessage> CallAsync(HttpClient client, string code) => code switch
    {
        FeatureCodes.ShopItems => client.PostAsJsonAsync("/api/shop/purchase", new PurchaseShopItemRequest(Guid.NewGuid(), 1, Guid.NewGuid())),
        FeatureCodes.ShopEvents => client.PostAsJsonAsync($"/api/events/{Guid.NewGuid()}/shop/purchase", new PurchaseEventShopItemRequest(Guid.NewGuid(), Guid.NewGuid().ToString("N"))),
        FeatureCodes.Invites => client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(Guid.NewGuid())),
        FeatureCodes.Gifts => client.PostAsJsonAsync("/api/friends/gifts/send", new SendGiftRequest(Guid.NewGuid(), "x", "x", Guid.NewGuid().ToString("N"))),
        FeatureCodes.Nudges => client.PostAsync($"/api/friends/streaks/{Guid.NewGuid()}/nudge", null),
        FeatureCodes.Reactions => client.PostAsJsonAsync($"/api/feed/{Guid.NewGuid()}/reactions", new ToggleReactionRequest(ReactionType.Celebrate)),
        FeatureCodes.SignUp => client.PostAsJsonAsync("/api/auth/register", new RegisterRequest($"off_{Guid.NewGuid():N}@vinaflash.vn", TestAccounts.Password, "Người Mới")),
        FeatureCodes.WebFeedback => client.PostAsJsonAsync("/api/feedback", new FeedbackRequest("Một góp ý đủ dài", null)),
        FeatureCodes.AiTutor => client.PostAsJsonAsync("/api/ai-tutor/sessions", new StartAiTutorSessionRequest("cafe_ordering", "A1")),
        FeatureCodes.AiExplain => client.PostAsJsonAsync("/api/ai-tutor/explain", new AiExplainRequest(Guid.NewGuid())),
        FeatureCodes.AiSpeaking => client.PostAsJsonAsync("/api/speaking/assess", new AssessSpeakingRequest("Hello", "Hello", UseCloudProvider: true, HasAudioConsent: true)),
        FeatureCodes.Trial => client.PostAsync("/api/plans/trial", null),
        FeatureCodes.TopUp or FeatureCodes.Plans => BuyAsync(client, code == FeatureCodes.Plans ? ProductKind.Plan : ProductKind.Gems),
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, null)
    };

    private static readonly Dictionary<ProductKind, Guid> Products = [];

    private static Task<HttpResponseMessage> BuyAsync(HttpClient client, ProductKind kind, string? key = null) =>
        client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest(Products[kind], key ?? Guid.NewGuid().ToString("N")));

    private async Task LoadProductsAsync()
    {
        var rows = await _factory.WithDbAsync(db => db.TopUpPackages.AsNoTracking().Where(p => p.IsActive && !p.AdminOnly).ToListAsync());
        Products[ProductKind.Gems] = rows.First(p => p.Kind == ProductKind.Gems).Id;
        Products[ProductKind.Plan] = rows.First(p => p.Kind == ProductKind.Plan && p.Tier == PlanTier.Pro).Id;
    }

    [Theory]
    [InlineData(FeatureCodes.ShopItems)]
    [InlineData(FeatureCodes.ShopEvents)]
    [InlineData(FeatureCodes.Invites)]
    [InlineData(FeatureCodes.Gifts)]
    [InlineData(FeatureCodes.Nudges)]
    [InlineData(FeatureCodes.Reactions)]
    [InlineData(FeatureCodes.SignUp)]
    [InlineData(FeatureCodes.WebFeedback)]
    [InlineData(FeatureCodes.AiTutor)]
    [InlineData(FeatureCodes.AiExplain)]
    [InlineData(FeatureCodes.AiSpeaking)]
    [InlineData(FeatureCodes.TopUp)]
    [InlineData(FeatureCodes.Plans)]
    [InlineData(FeatureCodes.Trial)]
    public async Task SwitchedOff_AnswersFeatureOff_AndSwitchedOnLetsThrough(string code)
    {
        await LoadProductsAsync();
        var learner = await _factory.CreateAccountAsync();
        await SwitchAsync(code, false);
        await ShouldBeOffAsync(await CallAsync(learner.Client, code), code);

        await SwitchAsync(code, true);
        var open = await CallAsync(learner.Client, code);
        if (open.StatusCode == HttpStatusCode.Forbidden) (await CodeAsync(open)).Should().NotBe(FeatureService.ErrorCode);
    }

    [Fact]
    public void EveryRefusal_CanBeShownByTheApp_AsWritten()
    {
        foreach (var feature in FeatureCatalog.All)
        {
            UserMessageMapper.IsReadable(feature.OffMessage).Should().BeTrue($"app sẽ thay câu của {feature.Code} bằng câu chung");
        }
        FeatureCatalog.All.Select(f => f.Code).Should().OnlyHaveUniqueItems();
        FeatureCatalog.All.Should().OnlyContain(f => f.RuleKey.Length <= 100);
    }

    [Fact]
    public async Task EverythingOff_StillLetsPeopleLearn_Sync_SignIn_Block_Report_AndLeave()
    {
        var learner = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        foreach (var feature in FeatureCatalog.All) await SwitchAsync(feature.Code, false);

        var lessonId = await _factory.WithDbAsync(db => db.Lessons.Where(l => l.Status == ContentStatus.Published && l.Exercises.Any()).OrderBy(l => l.Unit!.SortOrder).ThenBy(l => l.SortOrder).Select(l => l.Id).FirstAsync());
        int count = await _factory.WithDbAsync(db => db.Exercises.CountAsync(e => e.LessonId == lessonId));
        var attempt = await learner.Client.PostAsJsonAsync("/api/progress/attempts", new SubmitLessonAttemptRequest(Guid.NewGuid(), lessonId, count, count, 0, 60));
        attempt.StatusCode.Should().Be(HttpStatusCode.OK, await attempt.Content.ReadAsStringAsync());
        (await attempt.Content.ReadFromJsonAsync<LessonAttemptResultDto>())!.XpAwarded.Should().BeGreaterThan(0);

        (await learner.Client.PostAsJsonAsync("/api/sync/push", new SyncPushRequest([], [], []))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await learner.Client.GetAsync("/api/sync/pull")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await learner.Client.GetAsync("/api/home")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await learner.Client.PostAsJsonAsync("/api/auth/login", new LoginRequest(learner.Email, TestAccounts.Password))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await learner.Client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(learner.Auth.RefreshToken))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await learner.Client.PostAsync($"/api/friends/{other.Id}/block", null)).IsSuccessStatusCode.Should().BeTrue();
        (await learner.Client.PostAsJsonAsync("/api/friends/reports", new CreateUserReportRequest(other.Id, ReportReason.Spam, "Gửi tin rác liên tục"))).StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
        (await learner.Client.GetAsync("/api/privacy/export")).StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SalesPaused_StillCreditsMoneyForOrdersMadeBefore()
    {
        await LoadProductsAsync();
        var learner = await _factory.CreateAccountAsync();
        string key = Guid.NewGuid().ToString("N");
        var created = await BuyAsync(learner.Client, ProductKind.Gems, key);
        created.StatusCode.Should().Be(HttpStatusCode.OK, await created.Content.ReadAsStringAsync());
        var order = (await created.Content.ReadFromJsonAsync<PaymentOrderDto>())!;
        int before = (await learner.Client.GetFromJsonAsync<WalletDto>("/api/wallet"))!.Gems;

        (await _admin.Client.PostAsJsonAsync("/api/admin/features/emergency", new { area = "money", stop = true, reason = Reason })).StatusCode.Should().Be(HttpStatusCode.OK);

        await ShouldBeOffAsync(await BuyAsync(learner.Client, ProductKind.Gems), FeatureCodes.TopUp);
        (await learner.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!.Enabled.Should().BeFalse("app phải tự ẩn nút nạp");
        (await learner.Client.GetFromJsonAsync<PlanCatalogDto>("/api/plans"))!.Should().Match<PlanCatalogDto>(c => !c.Enabled && !c.TrialAvailable && c.Products.Count == 0);
        (await (await BuyAsync(learner.Client, ProductKind.Gems, key)).Content.ReadFromJsonAsync<PaymentOrderDto>())!.Id.Should().Be(order.Id, "đơn đã tạo vẫn mở lại được");

        await _factory.CreateClient().PayAsync(order.Code, order.AmountVnd);
        (await learner.Client.PostAsync($"/api/payments/orders/{order.Id}/check", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await learner.Client.GetFromJsonAsync<WalletDto>("/api/wallet"))!.Gems.Should().Be(before + order.Gems);
    }

    [Fact]
    public async Task StatusFieldsTheAppReads_FollowTheSwitches()
    {
        var learner = await _factory.CreateAccountAsync();
        async Task<HomeDto> HomeAsync() => (await learner.Client.GetFromJsonAsync<HomeDto>("/api/home"))!;
        (await HomeAsync()).AiTutorEnabled.Should().BeTrue();

        await SwitchAsync(FeatureCodes.AiTutor, false);
        await SwitchAsync(FeatureCodes.Hearts, true);
        await SwitchAsync(FeatureCodes.Energy, false);
        var home = await HomeAsync();
        home.AiTutorEnabled.Should().BeFalse();
        home.HeartsEnabled.Should().BeTrue();
        (await learner.Client.GetFromJsonAsync<EnergyDto>("/api/energy"))!.Enabled.Should().BeFalse();
        (await learner.Client.GetFromJsonAsync<AuthFeaturesDto>("/api/auth/features"))!.Energy!.Enabled.Should().BeFalse();

        // Khóa cũ vẫn là nơi giữ giá trị, không sinh khóa thứ hai cho cùng một việc
        (await _factory.WithDbAsync(db => db.AppSettings.Where(s => s.Key == "ai.tutor.enabled").Select(s => s.ValueJson).SingleAsync())).Should().Be("false");
    }

    [Fact]
    public async Task SwitchingEnergy_KeepsEveryOtherRule()
    {
        await _factory.SetAsync(EnergyRules.SettingKey, """{"enabled":true,"max":42,"lessonCost":7}""");
        await SwitchAsync(FeatureCodes.Energy, false);
        await SwitchAsync(FeatureCodes.Energy, true);
        var json = await _factory.WithDbAsync(db => db.AppSettings.Where(s => s.Key == EnergyRules.SettingKey).Select(s => s.ValueJson).SingleAsync());
        EnergyRules.Parse(json).Should().Match<EnergyRules>(r => r.Enabled && r.Max == 42 && r.LessonCost == 7);
    }

    [Fact]
    public async Task Audience_AdminsOnly_AndNamedPeople()
    {
        var learner = await _factory.CreateAccountAsync();
        var chosen = await _factory.CreateAccountAsync();
        (await PutAsync(FeatureCodes.Invites, new { on = true, audience = "admins", reason = Reason })).StatusCode.Should().Be(HttpStatusCode.OK);
        await ShouldBeOffAsync(await CallAsync(learner.Client, FeatureCodes.Invites), FeatureCodes.Invites);
        (await CallAsync(_admin.Client, FeatureCodes.Invites)).StatusCode.Should().NotBe(HttpStatusCode.Forbidden);

        (await PutAsync(FeatureCodes.Invites, new { on = true, audience = "people", userIds = new[] { chosen.Id }, reason = Reason })).StatusCode.Should().Be(HttpStatusCode.OK);
        await ShouldBeOffAsync(await CallAsync(learner.Client, FeatureCodes.Invites), FeatureCodes.Invites);
        (await CallAsync(chosen.Client, FeatureCodes.Invites)).StatusCode.Should().NotBe(HttpStatusCode.Forbidden);

        var state = await StateAsync(FeatureCodes.Invites);
        state.Should().Match<FeatureState>(s => s.IsOn && s.IsEffective && s.Why == "limited");
        state.People.Should().ContainSingle(p => p.Email == chosen.Email);

        (await CodeAsync(await PutAsync(FeatureCodes.SignUp, new { on = true, audience = "admins", reason = Reason }))).Should().Be("INVALID_AUDIENCE");
        (await CodeAsync(await PutAsync(FeatureCodes.Invites, new { on = true, audience = "people", userIds = Array.Empty<Guid>(), reason = Reason }))).Should().Be("INVALID_AUDIENCE");
    }

    [Fact]
    public void Percent_IsStable_AndGrowingItKeepsEveryoneAlreadyIn()
    {
        var people = Enumerable.Range(0, 4000).Select(i => new Guid(i, 7, 7, new byte[8])).ToList();
        HashSet<Guid> In(string code, int percent) => people.Where(p => FeatureRule.IsInPercent(code, p, percent)).ToHashSet();
        var ten = In(FeatureCodes.Gifts, 10);
        ten.Should().BeEquivalentTo(In(FeatureCodes.Gifts, 10));
        ten.Count.Should().BeInRange(300, 500);
        ten.Should().BeSubsetOf(In(FeatureCodes.Gifts, 20));
        In(FeatureCodes.Gifts, 0).Should().BeEmpty();
        In(FeatureCodes.Gifts, 100).Should().HaveCount(people.Count);
        ten.SetEquals(In(FeatureCodes.Nudges, 10)).Should().BeFalse("hai chức năng không được luôn rơi vào cùng một nhóm người");
    }

    [Fact]
    public async Task Schedule_IsWorkedOutWhenAsked_WithoutAnyBackgroundJob()
    {
        var learner = await _factory.CreateAccountAsync();
        var now = _factory.Clock.UtcNow;
        (await PutAsync(FeatureCodes.Nudges, new { on = true, offAtUtc = now.AddHours(1), onAtUtc = now.AddHours(3), reason = Reason })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await CallAsync(learner.Client, FeatureCodes.Nudges)).StatusCode.Should().NotBe(HttpStatusCode.Forbidden);

        // Token sống 15 phút nên hỏi thẳng dịch vụ thay vì gọi qua mạng
        async Task<bool> OnAsync(double hours)
        {
            _factory.Clock.Offset = TimeSpan.FromHours(hours);
            using var scope = _factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IFeatureService>().IsOnAsync(FeatureCodes.Nudges, learner.Id);
        }
        (await OnAsync(0.9)).Should().BeTrue();
        (await OnAsync(1.1)).Should().BeFalse();
        (await OnAsync(3.1)).Should().BeTrue();

        _factory.Clock.Offset = TimeSpan.Zero;
        (await CodeAsync(await PutAsync(FeatureCodes.Nudges, new { on = true, offAtUtc = now.AddHours(-1), reason = Reason }))).Should().Be("INVALID_SCHEDULE");
        (await PutAsync(FeatureCodes.Nudges, new { on = false, onAtUtc = _factory.Clock.UtcNow.AddHours(2), reason = Reason })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await StateAsync(FeatureCodes.Nudges)).Should().Match<FeatureState>(s => !s.IsOn && s.Why == "scheduled");
    }

    [Fact]
    public async Task ChangingTheOldKeyElsewhere_CancelsAPastSchedule()
    {
        var now = _factory.Clock.UtcNow;
        (await PutAsync(FeatureCodes.Energy, new { on = true, offAtUtc = now.AddMinutes(5), reason = Reason })).StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Clock.Offset = TimeSpan.FromMinutes(6);
        (await StateAsync(FeatureCodes.Energy)).Should().Match<FeatureState>(s => !s.IsOn && s.Why == "ended");
        (await _admin.Client.PutAsJsonAsync("/api/admin/plans/settings/energy", new { rules = new EnergyRules { Enabled = true }, reason = Reason })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await StateAsync(FeatureCodes.Energy)).IsOn.Should().BeTrue();
    }

    [Fact]
    public async Task BrokenValues_FallBackToTheDefault_AndShowOnTheStatusPage()
    {
        var learner = await _factory.CreateAccountAsync();
        await _factory.SetAsync("feature.shop.items", """{"on":"maybe"}""");
        await _factory.SetAsync("ai.tutor.enabled", "\"perhaps\"");
        await _factory.SetAsync(EnergyRules.SettingKey, "[]");
        (await CallAsync(learner.Client, FeatureCodes.ShopItems)).StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
        (await learner.Client.GetFromJsonAsync<EnergyDto>("/api/energy"))!.Enabled.Should().BeTrue();
        (await StateAsync(FeatureCodes.AiTutor)).IsOn.Should().BeFalse();

        var services = await _admin.Client.GetFromJsonAsync<JsonElement>("/api/admin/services");
        var row = services.EnumerateArray().Single(s => s.GetProperty("key").GetString() == "settings");
        row.GetProperty("configured").GetBoolean().Should().BeFalse();
        row.GetProperty("missing").EnumerateArray().Select(m => m.GetString()).Should().Contain(["feature.shop.items", "ai.tutor.enabled", EnergyRules.SettingKey]);

        await SwitchAsync(FeatureCodes.ShopItems, true);
        await SwitchAsync(FeatureCodes.Energy, true);
    }

    [Fact]
    public async Task TwoAdmins_TheSecondIsToldInsteadOfOverwriting()
    {
        var seen = await StateAsync(FeatureCodes.Gifts);
        (await PutAsync(FeatureCodes.Gifts, new { on = false, reason = Reason, revision = seen.Revision })).StatusCode.Should().Be(HttpStatusCode.OK);
        var late = await PutAsync(FeatureCodes.Gifts, new { on = true, reason = Reason, revision = seen.Revision });
        late.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CodeAsync(late)).Should().Be("DATA_CHANGED");
        (await StateAsync(FeatureCodes.Gifts)).IsOn.Should().BeFalse();
    }

    [Fact]
    public async Task History_KeepsBeforeAfterWhoAndWhy()
    {
        await SwitchAsync(FeatureCodes.Reactions, false);
        (await CodeAsync(await PutAsync(FeatureCodes.Reactions, new { on = true, reason = "ừ" }))).Should().Be("REASON_REQUIRED");
        var last = (await _admin.Client.GetFromJsonAsync<List<FeatureHistoryItem>>($"/api/admin/features/{FeatureCodes.Reactions}/history"))![0];
        last.ActorEmail.Should().Be(_admin.Email);
        last.Reason.Should().Be(Reason);
        last.After.On.Should().BeFalse();
        last.Before.On.Should().BeTrue();
    }

    [Fact]
    public async Task EmergencyStop_ForAi_TakesEffectAtOnce_AndCanBeUndone()
    {
        var learner = await _factory.CreateAccountAsync();
        var stop = await _admin.Client.PostAsJsonAsync("/api/admin/features/emergency", new { area = "ai", stop = true, reason = Reason });
        stop.StatusCode.Should().Be(HttpStatusCode.OK);
        (await learner.Client.GetFromJsonAsync<HomeDto>("/api/home"))!.AiTutorEnabled.Should().BeFalse();
        (await StateAsync(FeatureCodes.AiTutor)).Should().Match<FeatureState>(s => !s.IsEffective && s.Why == "emergency");
        (await _admin.Client.PostAsJsonAsync("/api/admin/features/emergency", new { area = "ai", stop = false, reason = Reason })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await learner.Client.GetFromJsonAsync<HomeDto>("/api/home"))!.AiTutorEnabled.Should().BeTrue();
        (await CodeAsync(await _admin.Client.PostAsJsonAsync("/api/admin/features/emergency", new { area = "money", stop = false, reason = Reason }))).Should().Be("INVALID_AREA");
    }

    [Fact]
    public async Task OldSwitches_NeverTouchedOnThisPage_KeepTheirOldAnswer()
    {
        var learner = await _factory.CreateAccountAsync();
        await _factory.SetAsync("ai.tutor.enabled", "false");
        var answer = await CallAsync(learner.Client, FeatureCodes.AiTutor);
        answer.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await CodeAsync(answer)).Should().Be("AI_TUTOR_DISABLED");
    }

    [Fact]
    public async Task OrdinaryPeople_CannotReachTheNewAdminPages()
    {
        var learner = await _factory.CreateAccountAsync();
        foreach (string path in new[] { "features", "features/push/history", "releases", "todo", "audit-logs/export", "league/seasons" })
        {
            (await learner.Client.GetAsync($"/api/admin/{path}")).StatusCode.Should().Be(HttpStatusCode.Forbidden, path);
            (await _factory.CreateClient().GetAsync($"/api/admin/{path}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized, path);
        }
        (await learner.Client.PutAsJsonAsync("/api/admin/features/push", new { on = true, reason = Reason })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await learner.Client.PostAsJsonAsync("/api/admin/features/emergency", new { area = "ai", stop = true, reason = Reason })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await learner.Client.PostAsync("/api/admin/releases/sync", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await learner.Client.PostAsJsonAsync("/api/admin/releases/stores", new { name = "x" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
