using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VinaFlash.Api.Controllers;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Events;
using VinaFlash.Application.Feed;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Payments;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;
using static VinaFlash.Api.Controllers.Admin.AdminUserRestrictionsController;

namespace VinaFlash.Tests.Integration;

public sealed class UserRestrictionsApiFactory : EnergyApiFactory
{
    public CountingRestrictionAi Ai { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAiTutor>();
            services.AddSingleton<IAiTutor>(Ai);
        });
    }
}

public sealed class CountingRestrictionAi : IAiTutor
{
    private int calls;
    public int Calls => calls;
    public string ProviderName => "TestAi";
    public Task<AiTutorProviderResponse> GenerateReplyAsync(AiTutorProviderRequest request, CancellationToken ct = default)
    {
        Interlocked.Increment(ref calls);
        return new ReadyAi().GenerateReplyAsync(request, ct);
    }
}

public sealed class UserRestrictionsIntegrationTests(UserRestrictionsApiFactory factory) : IClassFixture<UserRestrictionsApiFactory>, IDisposable
{
    private const string Reason = "Lý do nội bộ không được gửi cho user";
    private static string Route(Guid id) => $"/api/admin/users/{id}/restrictions";
    public void Dispose() => factory.Clock.Offset = TimeSpan.Zero;

    private async Task<RestrictionDto> AddAsync(TestAccount admin, TestAccount user, string behavior, DateTimeOffset? end = null)
    {
        var response = await admin.Client.PostAsJsonAsync(Route(user.Id), new CreateRestrictionRequest(behavior, Reason, end, Guid.NewGuid()));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<RestrictionDto>())!;
    }

    private static async Task RestrictedAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, await response.Content.ReadAsStringAsync());
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Title.Should().Be(UserRestrictionService.ErrorCode);
        problem.Detail.Should().NotContain(Reason);
    }

    private async Task LiftAsync(TestAccount admin, TestAccount user, RestrictionDto row)
    {
        var response = await admin.Client.PostAsJsonAsync($"{Route(user.Id)}/{row.Id}/revoke", new RevokeRestrictionRequest("Đã xem xét lại", Guid.NewGuid()));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private async Task<FriendRequestDto> InviteAsync(TestAccount sender, TestAccount recipient)
    {
        var response = await sender.Client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(recipient.Id));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<FriendRequestDto>())!;
    }

    private async Task FriendsAsync(TestAccount a, TestAccount b)
    {
        var invite = await InviteAsync(a, b);
        (await b.Client.PostAsJsonAsync($"/api/friends/requests/{invite.FriendshipId}/respond", new RespondFriendRequestDto(true)))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task CreditAsync(TestAccount user, int amount = 1000)
    {
        using var scope = factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<IEconomyService>().CreditAsync(user.Id, CurrencyType.Coin, amount,
            WalletTransactionReason.AdminAdjustment, $"restriction-test:{Guid.NewGuid():N}", enforceDailyCoinCap: false)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task AdminAuthorization_AndTargetOwnership_AreEnforced()
    {
        var admin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        var other = await factory.CreateAccountAsync();
        var body = new CreateRestrictionRequest("Ai", Reason, null, Guid.NewGuid());
        using var anonymous = factory.CreateClient();
        (await anonymous.GetAsync(Route(user.Id))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsJsonAsync(Route(user.Id), body)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await user.Client.GetAsync(Route(user.Id))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await user.Client.PostAsJsonAsync(Route(other.Id), body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.Client.PostAsJsonAsync(Route(Guid.NewGuid()), body)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var row = await AddAsync(admin, user, "Ai");
        var revoke = new RevokeRestrictionRequest("Gỡ sau xem xét", Guid.NewGuid());
        (await user.Client.PostAsJsonAsync($"{Route(user.Id)}/{row.Id}/revoke", revoke)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.Client.PostAsJsonAsync($"{Route(other.Id)}/{row.Id}/revoke", revoke)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.GetAsync(Route(user.Id) + "?page=2147483647&pageSize=100")).StatusCode.Should().Be(HttpStatusCode.OK);
        await factory.WithDbAsync(async db => { (await db.UserBehaviorRestrictions.SingleAsync(r => r.Id == row.Id)).RevokedAtUtc.Should().BeNull(); return 0; });
    }

    [Theory]
    [InlineData("ai", "Valid reason", false, false)]
    [InlineData("6", "Valid reason", false, false)]
    [InlineData("Ai", "tiny", false, false)]
    [InlineData("Ai", "Valid reason", true, false)]
    [InlineData("Ai", "Valid reason", false, true)]
    public async Task InvalidInput_DoesNotWrite(string behavior, string reason, bool missingKey, bool past)
    {
        var admin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        var response = await admin.Client.PostAsJsonAsync(Route(user.Id), new CreateRestrictionRequest(behavior, reason,
            past ? factory.Clock.UtcNow.AddSeconds(-1) : null, missingKey ? Guid.Empty : Guid.NewGuid()));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await factory.WithDbAsync(db => db.UserBehaviorRestrictions.CountAsync(r => r.UserId == user.Id))).Should().Be(0);
    }

    [Fact]
    public async Task CreateAndRevoke_ReplayIsStable_ConflictsDoNotDuplicateAudit()
    {
        var admin = await factory.CreateAccountAsync(true);
        var otherAdmin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        var body = new CreateRestrictionRequest("Ai", "  Valid reason  ", factory.Clock.UtcNow.AddMinutes(2), Guid.NewGuid());
        var first = await admin.Client.PostAsJsonAsync(Route(user.Id), body);
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var row = (await first.Content.ReadFromJsonAsync<RestrictionDto>())!;
        row.Reason.Should().Be("Valid reason");
        (await admin.Client.PostAsJsonAsync(Route(user.Id), body)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await otherAdmin.Client.PostAsJsonAsync(Route(user.Id), body)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync(Route(user.Id), body with { Behavior = "Purchases" })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync(Route(user.Id), body with { IdempotencyKey = Guid.NewGuid() })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        var revoke = new RevokeRestrictionRequest("Review complete", Guid.NewGuid());
        (await admin.Client.PostAsJsonAsync($"{Route(user.Id)}/{row.Id}/revoke", revoke)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.Client.PostAsJsonAsync($"{Route(user.Id)}/{row.Id}/revoke", revoke)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.Client.PostAsJsonAsync($"{Route(user.Id)}/{row.Id}/revoke", revoke with { Reason = "Different reason" })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await otherAdmin.Client.PostAsJsonAsync($"{Route(user.Id)}/{row.Id}/revoke", revoke)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        var replacement = await AddAsync(admin, user, "Ai");
        (await admin.Client.PostAsJsonAsync($"{Route(user.Id)}/{replacement.Id}/revoke", revoke)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        factory.Clock.Offset = TimeSpan.FromMinutes(3);
        (await admin.Client.PostAsJsonAsync(Route(user.Id), body)).StatusCode.Should().Be(HttpStatusCode.OK);
        await factory.WithDbAsync(async db =>
        {
            var audits = await db.AuditLogs.Where(a => a.EntityId == user.Id.ToString() && a.Action.StartsWith("USER_RESTRICTION_")).ToListAsync();
            audits.Should().HaveCount(3).And.OnlyContain(a => a.ActorUserId == admin.Id && a.EntityType == "User");
            audits.Single(a => a.Action == "USER_RESTRICTION_REVOKE").MetadataJson.Should().Contain("revokedAtUtc").And.Contain("Review complete");
            (await db.UserBehaviorRestrictions.SingleAsync(r => r.Id == replacement.Id)).RevokedAtUtc.Should().BeNull();
            return 0;
        });
    }

    [Fact]
    public async Task ConcurrentCreateAndRevoke_OnlyOneRuleAndAuditWin()
    {
        var admin = await factory.CreateAccountAsync(true);
        var otherAdmin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        var body = new CreateRestrictionRequest("Ai", Reason, null, Guid.NewGuid());
        var creates = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => admin.Client.PostAsJsonAsync(Route(user.Id), body)));
        creates.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        var row = (await creates[0].Content.ReadFromJsonAsync<RestrictionDto>())!;
        var lifts = await Task.WhenAll(admin.Client.PostAsJsonAsync($"{Route(user.Id)}/{row.Id}/revoke", new RevokeRestrictionRequest("First review", Guid.NewGuid())),
            otherAdmin.Client.PostAsJsonAsync($"{Route(user.Id)}/{row.Id}/revoke", new RevokeRestrictionRequest("Second review", Guid.NewGuid())));
        lifts.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        lifts.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(1);
        (await factory.WithDbAsync(db => db.UserBehaviorRestrictions.CountAsync(r => r.UserId == user.Id))).Should().Be(1);
        (await factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.EntityId == user.Id.ToString() && a.Action.StartsWith("USER_RESTRICTION_")))).Should().Be(2);
    }

    [Fact]
    public async Task ConcurrentDifferentCreateKeys_AndSharedRevokeKey_CannotOverrideRules()
    {
        var admin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        var creates = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => admin.Client.PostAsJsonAsync(Route(user.Id), new CreateRestrictionRequest("Ai", Reason, null, Guid.NewGuid()))));
        creates.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        creates.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(2);
        var ai = (await creates.Single(r => r.StatusCode == HttpStatusCode.OK).Content.ReadFromJsonAsync<RestrictionDto>())!;
        var purchase = await AddAsync(admin, user, "Purchases");
        var revoke = new RevokeRestrictionRequest("Shared review key", Guid.NewGuid());
        var lifts = await Task.WhenAll(new[] { ai, purchase }.Select(row => admin.Client.PostAsJsonAsync($"{Route(user.Id)}/{row.Id}/revoke", revoke)));
        lifts.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        lifts.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(1);
        (await factory.WithDbAsync(db => db.UserBehaviorRestrictions.CountAsync(r => r.UserId == user.Id && r.RevokedAtUtc == null))).Should().Be(1);
    }

    [Fact]
    public async Task ExpiryIsImmediate_ReapplyPreservesHistory_AndOldRevokeCannotLiftNewRule()
    {
        var admin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        var friend = await factory.CreateAccountAsync();
        var first = await AddAsync(admin, user, "Friendships", factory.Clock.UtcNow.AddMinutes(1));
        await RestrictedAsync(await user.Client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(friend.Id)));
        factory.Clock.Offset = TimeSpan.FromMinutes(2);
        await InviteAsync(user, friend);
        var second = await AddAsync(admin, user, "Friendships");
        (await admin.Client.PostAsJsonAsync($"{Route(user.Id)}/{first.Id}/revoke", new RevokeRestrictionRequest("Old rule review", Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        await RestrictedAsync(await friend.Client.PostAsJsonAsync($"/api/friends/requests/{(await factory.WithDbAsync(db => db.Friendships.SingleAsync(f => f.RequesterId == user.Id))).Id}/respond", new RespondFriendRequestDto(true)));
        var list = (await admin.Client.GetFromJsonAsync<VinaFlash.Application.DTOs.PagedResult<RestrictionDto>>(Route(user.Id)))!;
        list.Items.First().Id.Should().Be(second.Id);
        list.Items.Single(r => r.Id == first.Id).Status.Should().Be("expired");
        await LiftAsync(admin, user, second);
        (await friend.Client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(user.Id))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Friendships_BlockEitherParticipant_ExplicitAndImplicitAccept_ButAllowDecline(bool restrictSender)
    {
        var admin = await factory.CreateAccountAsync(true);
        var sender = await factory.CreateAccountAsync();
        var recipient = await factory.CreateAccountAsync();
        var stranger = await factory.CreateAccountAsync();
        var invite = await InviteAsync(sender, recipient);
        var subject = restrictSender ? sender : recipient;
        await AddAsync(admin, subject, "Friendships");
        await RestrictedAsync(await recipient.Client.PostAsJsonAsync($"/api/friends/requests/{invite.FriendshipId}/respond", new RespondFriendRequestDto(true)));
        await RestrictedAsync(await recipient.Client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(sender.Id)));
        (await stranger.Client.PostAsJsonAsync($"/api/friends/requests/{invite.FriendshipId}/respond", new RespondFriendRequestDto(true))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await factory.WithDbAsync(db => db.Friendships.SingleAsync(f => f.Id == invite.FriendshipId))).Status.Should().Be(FriendshipStatus.Pending);
        (await recipient.Client.PostAsJsonAsync($"/api/friends/requests/{invite.FriendshipId}/respond", new RespondFriendRequestDto(false))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await sender.Client.DeleteAsync($"/api/friends/{recipient.Id}")).StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
        (await subject.Client.PostAsync($"/api/friends/{stranger.Id}/follow", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        await InviteAsync(admin, stranger);
    }

    [Fact]
    public async Task GiftAndNudge_DenyBeforeDebitOrNotification_ReceivingAndOpeningStillWork()
    {
        var admin = await factory.CreateAccountAsync(true);
        var sender = await factory.CreateAccountAsync();
        var recipient = await factory.CreateAccountAsync();
        await FriendsAsync(sender, recipient);
        await CreditAsync(sender);
        await CreditAsync(recipient);
        await factory.WithDbAsync(async db =>
        {
            foreach (var id in new[] { sender.Id, recipient.Id })
            {
                var user = await db.Users.SingleAsync(u => u.Id == id);
                user.CreatedAt = factory.Clock.UtcNow.AddDays(-5);
                db.LessonAttempts.Add(new LessonAttempt { UserId = id, LessonId = await db.Lessons.Select(l => l.Id).FirstAsync(), TotalQuestions = 1, CorrectCount = 1, IsPassed = true, CompletedAt = factory.Clock.UtcNow });
            }
            return await db.SaveChangesAsync();
        });
        var giftRule = await AddAsync(admin, sender, "GiftSending");
        var nudgeRule = await AddAsync(admin, sender, "Nudges");
        var txBefore = await factory.WithDbAsync(db => db.WalletTransactions.CountAsync(t => t.UserId == sender.Id));
        var notificationsBefore = await factory.WithDbAsync(db => db.NotificationLogs.CountAsync(n => n.UserId == recipient.Id));
        await RestrictedAsync(await sender.Client.PostAsJsonAsync("/api/friends/gifts/send", new SendGiftRequest(recipient.Id, "gift_lucky_coins", "msg_keep_going", Guid.NewGuid().ToString("N"))));
        await RestrictedAsync(await sender.Client.PostAsync($"/api/friends/streaks/{recipient.Id}/nudge", null));
        (await factory.WithDbAsync(db => db.WalletTransactions.CountAsync(t => t.UserId == sender.Id))).Should().Be(txBefore);
        (await factory.WithDbAsync(db => db.NotificationLogs.CountAsync(n => n.UserId == recipient.Id))).Should().Be(notificationsBefore);
        (await factory.WithDbAsync(db => db.FriendGifts.CountAsync(g => g.SenderUserId == sender.Id))).Should().Be(0);
        var received = await recipient.Client.PostAsJsonAsync("/api/friends/gifts/send", new SendGiftRequest(sender.Id, "gift_lucky_coins", "msg_keep_going", Guid.NewGuid().ToString("N")));
        received.StatusCode.Should().Be(HttpStatusCode.OK, await received.Content.ReadAsStringAsync());
        var gift = (await received.Content.ReadFromJsonAsync<GiftInboxItemDto>())!;
        (await sender.Client.PostAsync($"/api/friends/gifts/{gift.GiftId}/open", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        await LiftAsync(admin, sender, giftRule);
        (await sender.Client.PostAsJsonAsync("/api/friends/gifts/send", new SendGiftRequest(recipient.Id, "gift_lucky_coins", "msg_keep_going", Guid.NewGuid().ToString("N")))).StatusCode.Should().Be(HttpStatusCode.OK);
        await RestrictedAsync(await sender.Client.PostAsync($"/api/friends/streaks/{recipient.Id}/nudge", null));
        await LiftAsync(admin, sender, nudgeRule);
        (await sender.Client.PostAsync($"/api/friends/streaks/{recipient.Id}/nudge", null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reactions_DenyAddChangeRestore_ButAllowRemovingExistingReaction()
    {
        var admin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        var ev = new ActivityEvent { UserId = user.Id, EventType = ActivityEventType.StreakMilestone, PayloadJson = "{}", Visibility = ProfileVisibility.Public, DedupeKey = Guid.NewGuid().ToString("N") };
        await factory.WithDbAsync(async db => { db.ActivityEvents.Add(ev); return await db.SaveChangesAsync(); });
        var route = $"/api/feed/{ev.Id}/reactions";
        (await user.Client.PostAsJsonAsync(route, new ToggleReactionRequest(ReactionType.Heart))).StatusCode.Should().Be(HttpStatusCode.OK);
        var row = await AddAsync(admin, user, "Reactions");
        await RestrictedAsync(await user.Client.PostAsJsonAsync(route, new ToggleReactionRequest(ReactionType.Fire)));
        (await factory.WithDbAsync(db => db.ActivityReactions.SingleAsync(r => r.UserId == user.Id))).Reaction.Should().Be(ReactionType.Heart);
        (await user.Client.PostAsJsonAsync(route, new ToggleReactionRequest(ReactionType.Heart))).StatusCode.Should().Be(HttpStatusCode.OK);
        await RestrictedAsync(await user.Client.PostAsJsonAsync(route, new ToggleReactionRequest(ReactionType.Heart)));
        var other = new ActivityEvent { UserId = user.Id, PayloadJson = "{}", DedupeKey = Guid.NewGuid().ToString("N") };
        await factory.WithDbAsync(async db => { db.ActivityEvents.Add(other); return await db.SaveChangesAsync(); });
        await RestrictedAsync(await user.Client.PostAsJsonAsync($"/api/feed/{other.Id}/reactions", new ToggleReactionRequest(ReactionType.Heart)));
        (await user.Client.PostAsJsonAsync($"/api/feed/{Guid.NewGuid()}/reactions", new ToggleReactionRequest(ReactionType.Heart))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        await LiftAsync(admin, user, row);
        (await user.Client.PostAsJsonAsync(route, new ToggleReactionRequest(ReactionType.Fire))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Purchases_DenyEveryNewPurchase_AllowReadingAndSettlingOldOrder()
    {
        var admin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateLearnerAsync(0);
        await CreditAsync(user);
        var shop = (await user.Client.GetFromJsonAsync<List<ShopItemDto>>("/api/shop"))!.Single(i => i.Code == "streak_freeze");
        var catalog = (await user.Client.GetFromJsonAsync<TopUpCatalogDto>("/api/payments/packages"))!;
        var pack = catalog.Packages.Single(p => p.PriceVnd == 19_000);
        var old = await user.Client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest(pack.Id, Guid.NewGuid().ToString("N")));
        old.StatusCode.Should().Be(HttpStatusCode.OK);
        var order = (await old.Content.ReadFromJsonAsync<PaymentOrderDto>())!;
        var row = await AddAsync(admin, user, "Purchases");
        var txBefore = await factory.WithDbAsync(db => db.WalletTransactions.CountAsync(t => t.UserId == user.Id));
        await RestrictedAsync(await user.Client.PostAsJsonAsync("/api/shop/purchase", new PurchaseShopItemRequest(shop.Id, 1, Guid.NewGuid())));
        await RestrictedAsync(await user.Client.PostAsJsonAsync("/api/energy/buy", new BuyEnergyRequest(CurrencyType.Coin, Guid.NewGuid())));
        await RestrictedAsync(await user.Client.PostAsJsonAsync("/api/payments/orders", new CreatePaymentOrderRequest(pack.Id, Guid.NewGuid().ToString("N"))));
        var eventShop = await factory.WithDbAsync(db => db.EventShopItems.FirstAsync());
        await RestrictedAsync(await user.Client.PostAsJsonAsync($"/api/events/{eventShop.SeasonalEventId}/shop/purchase", new PurchaseEventShopItemRequest(eventShop.Id, Guid.NewGuid().ToString("N"))));
        (await factory.WithDbAsync(db => db.WalletTransactions.CountAsync(t => t.UserId == user.Id))).Should().Be(txBefore);
        (await factory.WithDbAsync(db => db.PaymentOrders.CountAsync(o => o.UserId == user.Id))).Should().Be(1);
        (await factory.WithDbAsync(db => db.UserInventoryItems.CountAsync(i => i.UserId == user.Id))).Should().Be(0);
        (await user.Client.GetAsync("/api/shop")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await user.Client.PostAsJsonAsync("/api/energy/sync", new SyncEnergyRequest([]))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await user.Client.PostAsync("/api/plans/trial", null)).StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
        using var webhook = factory.CreateClient();
        await webhook.PayAsync(order.Code, pack.PriceVnd);
        var settled = await user.Client.PostAsync($"/api/payments/orders/{order.Id}/check", null);
        settled.StatusCode.Should().Be(HttpStatusCode.OK);
        (await settled.Content.ReadFromJsonAsync<PaymentOrderDto>())!.Status.Should().Be(PaymentOrderStatus.Paid);
        (await user.Client.GetFromJsonAsync<WalletDto>("/api/wallet"))!.Gems.Should().Be(order.Gems);
        await LiftAsync(admin, user, row);
        (await user.Client.PostAsJsonAsync("/api/shop/purchase", new PurchaseShopItemRequest(shop.Id, 1, Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Ai_DenyAllGenerationBeforeSseOrQuota_AllowHistoryAndLocalAssessment()
    {
        var admin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        (await user.Client.PutAsJsonAsync("/api/privacy/consents", new UpdateConsentsRequest(1995, false, false, true, false, PrivacyAndModerationPolicy.AiConsentVersion))).EnsureSuccessStatusCode();
        await factory.SetAsync(AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey, "true");
        await factory.SetAsync(AiTutorPolicyAndGuardEngine.EmergencyDisabledKey, "false");
        var start = await user.Client.PostAsJsonAsync("/api/ai-tutor/sessions", new StartAiTutorSessionRequest("cafe_ordering"));
        start.StatusCode.Should().Be(HttpStatusCode.Created, await start.Content.ReadAsStringAsync());
        var session = (await start.Content.ReadFromJsonAsync<AiTutorSessionDto>())!;
        var row = await AddAsync(admin, user, "Ai");
        var messagesBefore = await factory.WithDbAsync(db => db.AiTutorMessages.CountAsync(m => m.SessionId == session.Id));
        var providerCallsBefore = factory.Ai.Calls;
        var request = new SendAiTutorMessageRequest("Hello my friend", false, Guid.NewGuid().ToString("N"));
        await RestrictedAsync(await user.Client.PostAsJsonAsync("/api/ai-tutor/sessions", new StartAiTutorSessionRequest("cafe_ordering")));
        await RestrictedAsync(await user.Client.PostAsJsonAsync($"/api/ai-tutor/sessions/{session.Id}/messages", request));
        var stream = await user.Client.PostAsJsonAsync($"/api/ai-tutor/sessions/{session.Id}/messages/stream", request);
        await RestrictedAsync(stream);
        stream.Content.Headers.ContentType!.MediaType.Should().NotBe("text/event-stream");
        (await stream.Content.ReadAsStringAsync()).Should().NotContain("data:");
        await RestrictedAsync(await user.Client.PostAsJsonAsync("/api/ai-tutor/explain", new AiExplainRequest(Guid.NewGuid())));
        await RestrictedAsync(await user.Client.PostAsync($"/api/ai-tutor/sessions/{session.Id}/practice-drill", null));
        await RestrictedAsync(await user.Client.PostAsJsonAsync("/api/speaking/assess", new AssessSpeakingRequest("Hello", "Hello", UseCloudProvider: true, HasAudioConsent: true)));
        factory.Ai.Calls.Should().Be(providerCallsBefore);
        (await factory.WithDbAsync(db => db.AiTutorSessions.CountAsync(s => s.UserId == user.Id))).Should().Be(1);
        (await factory.WithDbAsync(db => db.AiTutorMessages.CountAsync(m => m.SessionId == session.Id))).Should().Be(messagesBefore);
        (await factory.WithDbAsync(db => db.AiTutorUsageLogs.Where(u => u.UserId == user.Id).SumAsync(u => u.TurnsUsed))).Should().Be(0);
        (await user.Client.GetAsync($"/api/ai-tutor/sessions/{session.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await user.Client.GetAsync("/api/ai-tutor/status")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await user.Client.PostAsJsonAsync("/api/speaking/assess", new AssessSpeakingRequest("Hello", "Hello"))).StatusCode.Should().Be(HttpStatusCode.OK);
        await LiftAsync(admin, user, row);
        (await user.Client.PostAsJsonAsync($"/api/ai-tutor/sessions/{session.Id}/messages", request)).StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Ai.Calls.Should().BeGreaterThan(providerCallsBefore);
    }

    [Fact]
    public async Task AllSixRules_AreIndependent_AndDoNotRestrictAnotherUser()
    {
        var admin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        var other = await factory.CreateAccountAsync();
        var rows = new List<RestrictionDto>();
        foreach (var behavior in Enum.GetValues<RestrictedBehavior>()) rows.Add(await AddAsync(admin, user, behavior.ToString()));
        using var scope = factory.Services.CreateScope();
        var restrictions = scope.ServiceProvider.GetRequiredService<UserRestrictionService>();
        foreach (var behavior in Enum.GetValues<RestrictedBehavior>())
        {
            (await restrictions.IsRestrictedAsync(user.Id, behavior)).Should().BeTrue();
            (await restrictions.IsRestrictedAsync(other.Id, behavior)).Should().BeFalse();
        }
        await LiftAsync(admin, user, rows.Single(r => r.Behavior == "Ai"));
        (await restrictions.IsRestrictedAsync(user.Id, RestrictedBehavior.Ai)).Should().BeFalse();
        foreach (var behavior in Enum.GetValues<RestrictedBehavior>().Where(b => b != RestrictedBehavior.Ai))
            (await restrictions.IsRestrictedAsync(user.Id, behavior)).Should().BeTrue();
    }

    [Fact]
    public async Task List_AlwaysShowsActiveRuleBeforeMultiplePagesOfHistory()
    {
        var admin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        var active = await AddAsync(admin, user, "Ai");
        await factory.WithDbAsync(async db =>
        {
            var now = factory.Clock.UtcNow;
            await db.UserBehaviorRestrictions.Where(r => r.Id == active.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.StartsAtUtc, now.AddDays(-10)));
            for (int i = 0; i < 25; i++) db.UserBehaviorRestrictions.Add(new UserBehaviorRestriction
            {
                UserId = user.Id, Behavior = RestrictedBehavior.Nudges, Reason = "Expired historical rule", StartsAtUtc = now.AddHours(-2).AddMinutes(i),
                EndsAtUtc = now.AddHours(-1), ActiveSlot = null, CreatedByAdminId = admin.Id, IdempotencyKey = Guid.NewGuid()
            });
            return await db.SaveChangesAsync();
        });
        var first = (await admin.Client.GetFromJsonAsync<VinaFlash.Application.DTOs.PagedResult<RestrictionDto>>(Route(user.Id)))!;
        first.Items.First().Id.Should().Be(active.Id);
        first.Items.Should().HaveCount(20);
        first.TotalCount.Should().Be(26);
        first.TotalPages.Should().Be(2);
        var second = (await admin.Client.GetFromJsonAsync<VinaFlash.Application.DTOs.PagedResult<RestrictionDto>>(Route(user.Id) + "?page=2"))!;
        second.Items.Should().HaveCount(6).And.OnlyContain(r => r.Status == "expired");
        first.Items.Select(r => r.Id).Intersect(second.Items.Select(r => r.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task ConcurrentIdenticalRevoke_ReplaysOneAudit()
    {
        var admin = await factory.CreateAccountAsync(true);
        var user = await factory.CreateAccountAsync();
        var row = await AddAsync(admin, user, "Ai");
        var request = new RevokeRestrictionRequest("Review complete", Guid.NewGuid());
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => admin.Client.PostAsJsonAsync($"{Route(user.Id)}/{row.Id}/revoke", request)));
        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        (await factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.EntityId == user.Id.ToString() && a.Action == "USER_RESTRICTION_REVOKE"))).Should().Be(1);
    }
}
