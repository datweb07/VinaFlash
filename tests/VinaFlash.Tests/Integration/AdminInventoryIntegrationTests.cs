using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Events;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class AdminInventoryIntegrationTests : IClassFixture<TimedAccountLockApiFactory>
{
    private readonly TimedAccountLockApiFactory _factory;
    private const string Reason = "Support inventory adjustment";
    private static string Path(Guid id) => $"/api/admin/users/{id}/profile/inventory";
    private static AdminUserProfileController.InventoryChangeRequest Change(Guid item, int quantity = 1, string mode = "none",
        string? version = null, Guid? key = null, DateTimeOffset? end = null, string reason = Reason) =>
        new(item, quantity, mode, end, reason, key ?? Guid.NewGuid(), version);

    public AdminInventoryIntegrationTests(TimedAccountLockApiFactory factory)
    {
        _factory = factory;
        _factory.Clock.UtcNow = AccountLockClock.NowMicroseconds();
    }

    private async Task<ShopItem> Item(int? cap = null, bool active = true, int? duration = null, ShopItemCategory category = ShopItemCategory.Gift)
    {
        var item = new ShopItem { Code = $"inventory_{Guid.NewGuid():N}", Name = "Support replacement", IsActive = active,
            Category = category, MaxOwnedQuantity = cap, DurationMinutes = duration, Price = 10 };
        await _factory.WithDbAsync(async db => { db.ShopItems.Add(item); return await db.SaveChangesAsync(); });
        return item;
    }

    private async Task<UserInventoryItem> Seed(Guid user, ShopItem item, int quantity = 2, DateTime? expiry = null, bool deleted = false)
    {
        var row = new UserInventoryItem { UserId = user, ShopItemId = item.Id, Quantity = quantity, ExpiresAtUtc = expiry,
            IsDeleted = deleted, CreatedAt = _factory.Clock.UtcNow, UpdatedAt = _factory.Clock.UtcNow };
        await _factory.WithDbAsync(async db => { db.UserInventoryItems.Add(row); return await db.SaveChangesAsync(); });
        return row;
    }

    private async Task<AdminUserProfileController.InventoryEntry> Row(TestAccount admin, Guid user, Guid item) =>
        (await admin.Client.GetFromJsonAsync<PagedResult<AdminUserProfileController.InventoryEntry>>($"{Path(user)}?status=all"))!
            .Items.Single(i => i.ShopItemId == item);

    [Fact]
    public async Task Grant_Edit_Revoke_Regrant_ChangeClientInventoryWithoutChangingWalletOrLedger()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        var item = await Item(active: false);
        var grant = Change(item.Id, 2, key: Guid.NewGuid(), reason: $"  {Reason}  ");
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", grant)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", grant)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var row = await Row(admin, user.Id, item.Id);
        row.Quantity.Should().Be(2);
        row.ShopItemActive.Should().BeFalse();
        (await user.Client.GetFromJsonAsync<List<InventoryItemDto>>("/api/wallet/inventory"))!.Single().Quantity.Should().Be(2);
        (await other.Client.GetFromJsonAsync<List<InventoryItemDto>>("/api/wallet/inventory"))!.Should().BeEmpty();
        var end = new DateTimeOffset(_factory.Clock.UtcNow.AddDays(3)).ToOffset(TimeSpan.FromHours(7));
        var edit = Change(item.Id, 4, "custom", row.Version, end: end);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", edit)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        row = await Row(admin, user.Id, item.Id);
        row.Quantity.Should().Be(4);
        row.ExpiresAtUtc.Should().Be(end.UtcDateTime);
        var revoke = Change(item.Id, 0, "keep", row.Version);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/{row.Id}/revoke", revoke)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/{row.Id}/revoke", revoke)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await user.Client.GetFromJsonAsync<List<InventoryItemDto>>("/api/wallet/inventory"))!.Should().BeEmpty();
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(1);
        await _factory.WithDbAsync(async db =>
        {
            (await db.UserInventoryItems.IgnoreQueryFilters().CountAsync(i => i.UserId == user.Id)).Should().Be(1);
            (await db.Wallets.AnyAsync(w => w.UserId == user.Id)).Should().BeFalse();
            (await db.WalletTransactions.AnyAsync(t => t.UserId == user.Id)).Should().BeFalse();
            var audit = await db.AuditLogs.SingleAsync(a => a.Id == grant.IdempotencyKey);
            audit.ActorUserId.Should().Be(admin.Id);
            audit.Action.Should().Be("USER_INVENTORY_GRANT");
            using var metadata = JsonDocument.Parse(audit.MetadataJson!);
            metadata.RootElement.GetProperty("reason").GetString().Should().Be(Reason);
            metadata.RootElement.GetProperty("before").GetProperty("quantity").GetInt32().Should().Be(0);
            metadata.RootElement.GetProperty("after").GetProperty("quantity").GetInt32().Should().Be(2);
            (await db.AuditLogs.CountAsync(a => a.EntityId == user.Id.ToString())).Should().Be(4);
            return 0;
        });
        var history = await admin.Client.GetFromJsonAsync<PagedResult<AdminUserProfileController.AuditEntry>>($"/api/admin/users/{user.Id}/profile/audit");
        history!.Items.Should().HaveCount(4).And.OnlyContain(a => a.ActorUserId == admin.Id);
    }

    [Fact]
    public async Task NonAdminsAndAnonymous_CannotReadOrMutateInventory()
    {
        var user = await _factory.CreateAccountAsync();
        var item = await Item();
        foreach (var client in new[] { user.Client, _factory.CreateClient() })
        {
            var expected = client == user.Client ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
            (await client.GetAsync(Path(user.Id))).StatusCode.Should().Be(expected);
            (await client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id))).StatusCode.Should().Be(expected);
            (await client.PutAsJsonAsync($"{Path(user.Id)}/{Guid.NewGuid()}", Change(item.Id))).StatusCode.Should().Be(expected);
            (await client.PostAsJsonAsync($"{Path(user.Id)}/{Guid.NewGuid()}/revoke", Change(item.Id))).StatusCode.Should().Be(expected);
        }
    }

    [Theory]
    [InlineData(-1, "none", "Valid support reason", false)]
    [InlineData(0, "none", "Valid support reason", false)]
    [InlineData(1000001, "none", "Valid support reason", false)]
    [InlineData(1, "bad", "Valid support reason", false)]
    [InlineData(1, "none", " ", false)]
    [InlineData(1, "none", "abcd", false)]
    [InlineData(1, "custom", "Valid support reason", false)]
    [InlineData(1, "none", "Valid support reason", true)]
    public async Task InvalidGrant_IsRejectedWithoutAudit(int quantity, string mode, string reason, bool emptyKey)
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var item = await Item();
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id, quantity, mode, key: emptyKey ? Guid.Empty : null, reason: reason)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await _factory.WithDbAsync(async db =>
        {
            (await db.UserInventoryItems.AnyAsync(i => i.UserId == user.Id)).Should().BeFalse();
            (await db.AuditLogs.AnyAsync(a => a.EntityId == user.Id.ToString())).Should().BeFalse();
            return 0;
        });
    }

    [Fact]
    public async Task DeletedCatalog_CanOnlyBeRevoked_AndWrongTargetOrItemIsRejected()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        var item = await Item();
        await Seed(user.Id, item);
        await _factory.WithDbAsync(async db => { (await db.ShopItems.SingleAsync(i => i.Id == item.Id)).IsDeleted = true; return await db.SaveChangesAsync(); });
        var row = await Row(admin, user.Id, item.Id);
        row.ShopItemDeleted.Should().BeTrue();
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", Change(item.Id, 3, version: row.Version))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync($"{Path(other.Id)}/{row.Id}/revoke", Change(item.Id, 0, "keep", row.Version))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/{row.Id}/revoke", Change(item.Id, 0, "keep", row.Version))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(Guid.NewGuid())}/grant", Change(item.Id))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task StaleEditsAndKeyReuse_AreRejected_WhileExactReplayRemainsSuccessful()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var secondAdmin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        var item = await Item();
        await Seed(user.Id, item);
        var row = await Row(admin, user.Id, item.Id);
        var change = Change(item.Id, 3, "keep", row.Version);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", change)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", change)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", change with { Quantity = 4 })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await secondAdmin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", change)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync($"{Path(other.Id)}/grant", change)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", Change(item.Id, 1, "keep", row.Version))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(3);
    }

    [Fact]
    public async Task Expiry_IsEffectiveAtBoundary_InInventoryCatalogStreakCountAndConsumption()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var item = await Item(category: ShopItemCategory.StreakFreeze);
        var end = _factory.Clock.UtcNow.AddMinutes(5);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id, 2, "custom", end: end))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        _factory.Clock.UtcNow = end.AddTicks(-1);
        using (var scope = _factory.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<IEconomyService>().GetStreakFreezeCountAsync(user.Id)).Should().Be(2);
        _factory.Clock.UtcNow = end;
        (await user.Client.GetFromJsonAsync<List<InventoryItemDto>>("/api/wallet/inventory"))!.Should().BeEmpty();
        (await user.Client.GetFromJsonAsync<List<ShopItemDto>>("/api/shop"))!.Single(i => i.Id == item.Id).OwnedQuantity.Should().Be(0);
        using (var scope = _factory.Services.CreateScope())
        {
            var economy = scope.ServiceProvider.GetRequiredService<IEconomyService>();
            (await economy.GetStreakFreezeCountAsync(user.Id)).Should().Be(0);
            (await economy.TryConsumeStreakFreezeAsync(user.Id)).Should().BeFalse();
        }
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(2);
        (await user.Client.GetFromJsonAsync<JsonElement>($"/api/progress/streak-calendar?year={end.Year}&month={end.Month}"))
            .GetProperty("streakFreezes").GetInt32().Should().Be(0);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id, 1, "keep"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id, 1, "none"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(1);
    }

    [Fact]
    public async Task Grant_RestoresSoftDeletedRowAndUsesCatalogDuration_WithoutResurrectingExpiredStock()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var item = await Item(cap: 3, duration: 15);
        var original = await Seed(user.Id, item, 9, _factory.Clock.UtcNow.AddDays(-1), deleted: true);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id, 2, "catalog"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var row = await Row(admin, user.Id, item.Id);
        row.Id.Should().Be(original.Id);
        row.Quantity.Should().Be(2);
        row.IsDeleted.Should().BeFalse();
        row.ExpiresAtUtc.Should().Be(_factory.Clock.UtcNow.AddMinutes(30));
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id, 2, "catalog"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id, 1, "catalog"))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Row(admin, user.Id, item.Id)).ExpiresAtUtc.Should().Be(_factory.Clock.UtcNow.AddMinutes(45));
    }

    [Fact]
    public async Task FiltersAndSearch_IncludeExpiredEmptyAndDeletedRows_WithoutLeakingOtherUsers()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        var available = await Item();
        var expired = await Item();
        var empty = await Item();
        await Seed(user.Id, available);
        await Seed(user.Id, expired, expiry: _factory.Clock.UtcNow);
        await Seed(user.Id, empty, 0, deleted: true);
        await Seed(other.Id, available, 99);
        foreach (var (status, count) in new[] { ("all", 3), ("owned", 2), ("available", 1), ("expired", 1), ("empty", 1) })
        {
            var result = await admin.Client.GetFromJsonAsync<PagedResult<AdminUserProfileController.InventoryEntry>>($"{Path(user.Id)}?status={status}");
            result!.TotalCount.Should().Be(count);
            result.Items.Should().OnlyContain(i => i.Quantity != 99);
        }
        var search = await admin.Client.GetFromJsonAsync<PagedResult<AdminUserProfileController.InventoryEntry>>($"{Path(user.Id)}?status=all&search={available.Code.ToUpperInvariant()}&pageSize=500&page=-1");
        search!.TotalCount.Should().Be(1);
        search.Page.Should().Be(1);
        search.PageSize.Should().Be(100);
        (await admin.Client.GetAsync($"{Path(user.Id)}?status=invalid")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task EditingExpiry_CannotReactivateStockAboveCap_AndRequiresVersionAndARealChange()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var item = await Item(cap: 2);
        await Seed(user.Id, item, 8, _factory.Clock.UtcNow.AddDays(-1));
        var row = await Row(admin, user.Id, item.Id);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", Change(item.Id, 8, "none", row.Version))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", Change(item.Id, 2, "none"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", Change(item.Id, 8, "keep", row.Version))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", Change(item.Id, 2, "none", row.Version))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(2);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id, reason: new string('x', 301)))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ConcurrentAdminGrants_DoNotLoseStock_AndSameKeyIsOnlyAppliedOnce()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var item = await Item();
        var same = Change(item.Id);
        var duplicate = await Task.WhenAll(admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", same), admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", same));
        duplicate.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NoContent);
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(1);
        var first = Change(item.Id);
        var second = Change(item.Id);
        var results = await Task.WhenAll(admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", first), admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", second));
        results.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NoContent || r.StatusCode == HttpStatusCode.Conflict);
        var successes = results.Count(r => r.StatusCode == HttpStatusCode.NoContent);
        successes.Should().BeGreaterThan(0);
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(1 + successes);
    }

    [Fact]
    public async Task ExistingTrackedWriter_CannotOverwriteAdminChange_AndItsOtherWritesRollBack()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var item = await Item();
        await Seed(user.Id, item);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stale = await db.UserInventoryItems.SingleAsync(i => i.UserId == user.Id);
        var row = await Row(admin, user.Id, item.Id);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/{row.Id}/revoke", Change(item.Id, 0, "keep", row.Version))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        stale.Quantity--;
        var audit = new AuditLog { ActorUserId = admin.Id, EntityType = "User", EntityId = user.Id.ToString(), Action = "STALE_WRITE" };
        db.AuditLogs.Add(audit);
        await FluentActions.Awaiting(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateConcurrencyException>();
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(0);
        (await _factory.WithDbAsync(d => d.AuditLogs.AnyAsync(a => a.Id == audit.Id))).Should().BeFalse();
    }

    [Fact]
    public async Task PurchaseAfterExpirationOrRevocation_UsesOnlyNewQuantityAndRespectsOwnershipCap()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var item = await Item(cap: 2, category: ShopItemCategory.StreakFreeze);
        await Seed(user.Id, item, 2, _factory.Clock.UtcNow.AddSeconds(-1));
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IEconomyService>().CreditAsync(user.Id, CurrencyType.Coin, 100,
                WalletTransactionReason.AdminAdjustment, Guid.NewGuid().ToString(), enforceDailyCoinCap: false);
        (await user.Client.PostAsJsonAsync("/api/shop/purchase", new PurchaseShopItemRequest(item.Id, 1, Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.OK);
        var row = await Row(admin, user.Id, item.Id);
        row.Quantity.Should().Be(1);
        row.ExpiresAtUtc.Should().BeNull();
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/{row.Id}/revoke", Change(item.Id, 0, "keep", row.Version))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await user.Client.PostAsJsonAsync("/api/shop/purchase", new PurchaseShopItemRequest(item.Id, 1, Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(1);
        (await user.Client.GetFromJsonAsync<WalletDto>("/api/wallet"))!.Coins.Should().Be(80);
    }

    [Fact]
    public async Task GiftConsumption_RejectsExpiredStock_AndOpeningGiftDoesNotResurrectExpiredUnits()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var receiver = await _factory.CreateAccountAsync();
        var item = await _factory.WithDbAsync(db => db.ShopItems.SingleAsync(i => i.Code == "gift_lucky_coins"));
        await Seed(user.Id, item, 2, _factory.Clock.UtcNow);
        await _factory.WithDbAsync(async db =>
        {
            (await db.Users.SingleAsync(u => u.Id == user.Id)).CreatedAt = _factory.Clock.UtcNow.AddDays(-5);
            db.LessonAttempts.Add(new LessonAttempt { UserId = user.Id, LessonId = (await db.Lessons.FirstAsync()).Id,
                CorrectCount = 5, TotalQuestions = 5, IsPassed = true, CompletedAt = _factory.Clock.UtcNow });
            var ids = new[] { user.Id, receiver.Id }.Order().ToArray();
            db.Friendships.Add(new Friendship { UserAId = ids[0], UserBId = ids[1], RequesterId = user.Id, Status = FriendshipStatus.Accepted });
            return await db.SaveChangesAsync();
        });
        var catalog = await user.Client.GetFromJsonAsync<List<GiftCatalogItemDto>>("/api/friends/gifts/catalog");
        catalog!.Single(i => i.GiftCode == item.Code).OwnedInInventory.Should().Be(0);
        (await user.Client.PostAsJsonAsync("/api/friends/gifts/send", new SendGiftRequest(receiver.Id, item.Code, "msg_keep_going", Guid.NewGuid().ToString())))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(2);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id, 1))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await user.Client.PostAsJsonAsync("/api/friends/gifts/send", new SendGiftRequest(receiver.Id, item.Code, "msg_keep_going", Guid.NewGuid().ToString())))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be(0);
        var freeze = await _factory.WithDbAsync(db => db.ShopItems.SingleAsync(i => i.Code == "streak_freeze"));
        await Seed(receiver.Id, freeze, 7, _factory.Clock.UtcNow.AddDays(-1));
        var gift = new FriendGift { SenderUserId = user.Id, ReceiverUserId = receiver.Id, GiftCode = "gift_streak_freeze",
            GiftName = "Freeze reward", RewardKind = GiftRewardKind.StreakFreeze, RewardAmount = 1,
            ExpiresAtUtc = _factory.Clock.UtcNow.AddDays(1), IdempotencyKey = Guid.NewGuid().ToString() };
        await _factory.WithDbAsync(async db => { db.FriendGifts.Add(gift); return await db.SaveChangesAsync(); });
        (await receiver.Client.PostAsync($"/api/friends/gifts/{gift.Id}/open", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await receiver.Client.PostAsync($"/api/friends/gifts/{gift.Id}/open", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        var received = await Row(admin, receiver.Id, freeze.Id);
        received.Quantity.Should().Be(1);
        received.ExpiresAtUtc.Should().BeNull();
    }

    [Theory]
    [InlineData(EventRewardKind.ShopItem, false)]
    [InlineData(EventRewardKind.ShopItem, true)]
    [InlineData(EventRewardKind.AvatarPart, false)]
    [InlineData(EventRewardKind.AvatarPart, true)]
    [InlineData(EventRewardKind.Title, false)]
    [InlineData(EventRewardKind.Title, true)]
    public async Task EventReward_ReusesExpiredOrDeletedStock_AndReplayDoesNotGrantAgain(EventRewardKind kind, bool deleted)
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var eventId = await _factory.WithDbAsync(db => db.SeasonalEvents.Where(e => e.Code == "xmas_winter_2026").Select(e => e.Id).SingleAsync());
        var shopCode = kind switch
        {
            EventRewardKind.AvatarPart => "event_hat_santa",
            EventRewardKind.Title => "event_title_snow",
            _ => "streak_freeze"
        };
        var item = await _factory.WithDbAsync(db => db.ShopItems.SingleAsync(i => i.Code == shopCode));
        var original = await Seed(user.Id, item, 7, _factory.Clock.UtcNow.AddMinutes(-1), deleted);
        await _factory.WithDbAsync(async db =>
        {
            db.UserEventProgresses.Add(new UserEventProgress { UserId = user.Id, SeasonalEventId = eventId,
                EarnedCurrencyTotal = 500, CurrentCurrencyBalance = 500 });
            return await db.SaveChangesAsync();
        });
        if (kind == EventRewardKind.Title)
        {
            var reward = await _factory.WithDbAsync(db => db.EventShopItems.SingleAsync(i => i.SeasonalEventId == eventId && i.RewardKind == kind));
            var request = new PurchaseEventShopItemRequest(reward.Id, Guid.NewGuid().ToString());
            (await user.Client.PostAsJsonAsync($"/api/events/{eventId}/shop/purchase", request)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await user.Client.PostAsJsonAsync($"/api/events/{eventId}/shop/purchase", request)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        else
        {
            var tier = await _factory.WithDbAsync(db => db.EventRewardTiers.SingleAsync(t => t.SeasonalEventId == eventId && t.RewardKind == kind));
            (await user.Client.PostAsync($"/api/events/{eventId}/tiers/{tier.TierOrder}/claim", null)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await user.Client.PostAsync($"/api/events/{eventId}/tiers/{tier.TierOrder}/claim", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        var row = await Row(admin, user.Id, item.Id);
        row.Id.Should().Be(original.Id);
        row.Quantity.Should().Be(1);
        row.IsDeleted.Should().BeFalse();
        row.ExpiresAtUtc.Should().BeNull();
        (await user.Client.GetFromJsonAsync<List<InventoryItemDto>>("/api/wallet/inventory"))!.Single(i => i.ShopItemId == item.Id).Quantity.Should().Be(1);
    }

    [Theory]
    [InlineData("none", false)]
    [InlineData("custom", true)]
    public async Task InvalidExpiry_IsRejectedWithoutChangingStock(string mode, bool past)
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var item = await Item();
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id, 1, mode, end: _factory.Clock.UtcNow.AddMinutes(past ? -1 : 1))))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _factory.WithDbAsync(db => db.UserInventoryItems.AnyAsync(i => i.UserId == user.Id))).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConcurrentGrantAndPurchase_KeepSuccessfulQuantitiesAndWalletLedgerConsistent(bool existing)
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var item = await Item();
        if (existing) await Seed(user.Id, item, 1);
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IEconomyService>().CreditAsync(user.Id, CurrencyType.Coin, 100,
                WalletTransactionReason.AdminAdjustment, Guid.NewGuid().ToString(), enforceDailyCoinCap: false);
        var responses = await Task.WhenAll(admin.Client.PostAsJsonAsync($"{Path(user.Id)}/grant", Change(item.Id)),
            user.Client.PostAsJsonAsync("/api/shop/purchase", new PurchaseShopItemRequest(item.Id, 1, Guid.NewGuid())));
        responses[0].StatusCode.Should().BeOneOf(HttpStatusCode.NoContent, HttpStatusCode.Conflict);
        responses[1].StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Conflict);
        var grants = responses[0].StatusCode == HttpStatusCode.NoContent ? 1 : 0;
        var purchases = responses[1].StatusCode == HttpStatusCode.OK ? 1 : 0;
        (grants + purchases).Should().BeGreaterThan(0);
        (await Row(admin, user.Id, item.Id)).Quantity.Should().Be((existing ? 1 : 0) + grants + purchases);
        await _factory.WithDbAsync(async db =>
        {
            (await db.WalletTransactions.CountAsync(t => t.UserId == user.Id && t.Reason == WalletTransactionReason.ShopPurchase)).Should().Be(purchases);
            (await db.Wallets.SingleAsync(w => w.UserId == user.Id)).Coins.Should().Be(100 - item.Price * purchases);
            (await db.AuditLogs.CountAsync(a => a.EntityId == user.Id.ToString())).Should().Be(grants);
            return 0;
        });
    }

    [Fact]
    public async Task RevokedOrExpiredCosmetics_AreLockedAndNotRenderedOnOwnOrPublicProfile()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var item = await Item(category: ShopItemCategory.Frame);
        var frame = new AvatarPart { Code = $"frame_{Guid.NewGuid():N}", Name = "Support frame", Layer = AvatarLayerType.Frame,
            UnlockSource = AvatarUnlockSource.Shop, ShopItemCode = item.Code, IsActive = true };
        var title = new ProfileTitle { Code = $"title_{Guid.NewGuid():N}", Name = "Support title", UnlockSource = AvatarUnlockSource.Shop, ShopItemCode = item.Code, IsActive = true };
        await user.Client.GetAsync("/api/profile/me");
        await _factory.WithDbAsync(async db =>
        {
            db.AvatarParts.Add(frame);
            db.ProfileTitles.Add(title);
            (await db.UserAvatars.SingleAsync(a => a.UserId == user.Id)).FrameCode = frame.Code;
            var profile = await db.UserProfileCustomizations.SingleAsync(p => p.UserId == user.Id);
            profile.SelectedTitleCode = title.Code;
            profile.Visibility = ProfileVisibility.Public;
            return await db.SaveChangesAsync();
        });
        var end = _factory.Clock.UtcNow.AddMinutes(5);
        await Seed(user.Id, item, 1, end);
        (await user.Client.GetFromJsonAsync<CharacterProfileDto>("/api/profile/me"))!.Avatar.FrameCode.Should().Be(frame.Code);
        _factory.Clock.UtcNow = end;
        var expired = await user.Client.GetFromJsonAsync<CharacterProfileDto>("/api/profile/me");
        expired!.Avatar.FrameCode.Should().NotBe(frame.Code);
        expired.SelectedTitleCode.Should().BeNull();
        var wardrobe = await user.Client.GetFromJsonAsync<AvatarWardrobeDto>("/api/avatar/parts");
        wardrobe!.Parts.Single(p => p.Code == frame.Code).IsUnlocked.Should().BeFalse();
        wardrobe.Parts.Single(p => p.Code == frame.Code).IsEquipped.Should().BeFalse();
        var row = await Row(admin, user.Id, item.Id);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{row.Id}", Change(item.Id, 1, "none", row.Version))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await user.Client.GetFromJsonAsync<CharacterProfileDto>("/api/profile/me"))!.SelectedTitleCode.Should().Be(title.Code);
        row = await Row(admin, user.Id, item.Id);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/{row.Id}/revoke", Change(item.Id, 0, "keep", row.Version))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await user.Client.GetFromJsonAsync<CharacterProfileDto>("/api/profile/me"))!.Avatar.FrameCode.Should().NotBe(frame.Code);
        var publicProfile = await user.Client.GetFromJsonAsync<PublicUserProfileDto>($"/api/profiles/{expired.Username}");
        publicProfile!.Avatar.FrameCode.Should().NotBe(frame.Code);
        publicProfile.TitleName.Should().BeNull();
    }
}
