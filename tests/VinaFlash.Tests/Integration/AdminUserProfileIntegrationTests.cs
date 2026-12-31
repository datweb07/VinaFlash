using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class AdminUserProfileIntegrationTests : IClassFixture<EnergyApiFactory>, IAsyncLifetime
{
    private readonly EnergyApiFactory _factory;
    private TestAccount _admin = null!;
    private static readonly string[] Sections = ["wallet-transactions", "energy-transactions", "plan-periods", "inventory", "learning", "activity", "reports", "ai-reports", "notifications", "audit"];

    public AdminUserProfileIntegrationTests(EnergyApiFactory factory) => _factory = factory;
    public async Task InitializeAsync() => _admin = await _factory.CreateAccountAsync(admin: true);
    public Task DisposeAsync() => Task.CompletedTask;
    private static string Path(Guid id, string section = "") => $"/api/admin/users/{id}/profile{(section.Length == 0 ? "" : "/" + section)}";
    private async Task<PagedResult<T>> ReadAsync<T>(Guid id, string section, string query = "") =>
        (await _admin.Client.GetFromJsonAsync<PagedResult<T>>(Path(id, section) + query))!;

    [Fact]
    public async Task AllProfileEndpoints_RequireAdmin_AndReturnNotFoundForMissingUser()
    {
        var user = await _factory.CreateAccountAsync();
        using var anonymous = _factory.CreateClient();
        foreach (string section in Sections.Prepend(""))
        {
            (await anonymous.GetAsync(Path(user.Id, section))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await user.Client.GetAsync(Path(user.Id, section))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await _admin.Client.GetAsync(Path(Guid.NewGuid(), section))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
        (await _admin.Client.GetAsync(Path(user.Id, "reports") + "?direction=invalid")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task EmptyProfile_DoesNotInitializeWalletOrEnergy_AndHistoriesAreEmpty()
    {
        var user = await _factory.CreateAccountAsync();
        var before = await CountsAsync(user.Id);
        var profile = (await _admin.Client.GetFromJsonAsync<AdminUserProfileController.ProfileSnapshot>(Path(user.Id)))!;
        profile.Wallet.Should().BeNull();
        profile.Energy.Should().BeNull();
        profile.Plan.Tier.Should().Be(PlanTier.Free);
        foreach (string section in Sections)
        {
            var page = await ReadAsync<JsonElement>(user.Id, section);
            page.Items.Should().BeEmpty();
            page.TotalCount.Should().Be(0);
            page.TotalPages.Should().Be(0);
            page.Page.Should().Be(1);
        }
        (await CountsAsync(user.Id)).Should().Be(before);
    }

    private Task<(int Wallets, int Energy, int WalletEntries, int EnergyEntries, int Logs)> CountsAsync(Guid id) =>
        _factory.WithDbAsync(async db => (await db.Wallets.CountAsync(w => w.UserId == id), await db.EnergyAccounts.CountAsync(a => a.UserId == id),
            await db.WalletTransactions.CountAsync(t => t.UserId == id), await db.EnergyTransactions.CountAsync(t => t.UserId == id), await db.AuditLogs.CountAsync()));

    [Fact]
    public async Task Summary_ShowsSavedBalancesAndEffectivePlan_WithoutRefillingOldEnergy()
    {
        var user = await _factory.CreateAccountAsync();
        var now = _factory.Clock.UtcNow;
        await _factory.WithDbAsync(async db =>
        {
            db.Wallets.Add(new Wallet { UserId = user.Id, Coins = 125, Gems = 8 });
            db.EnergyAccounts.Add(new EnergyAccount { UserId = user.Id, Balance = 7, RefilledOn = DateOnly.FromDateTime(now.AddDays(-5)), WelcomeUntilUtc = now.AddDays(-1) });
            db.PlanPeriods.AddRange(
                new PlanPeriod { UserId = user.Id, Tier = PlanTier.Pro, Source = PlanSource.AdminGrant, StartsAtUtc = now.AddDays(-1), EndsAtUtc = now.AddDays(20), IdempotencyKey = Guid.NewGuid().ToString() },
                new PlanPeriod { UserId = user.Id, Tier = PlanTier.Max, Source = PlanSource.Purchase, StartsAtUtc = now.AddDays(20), EndsAtUtc = now.AddDays(30), IdempotencyKey = Guid.NewGuid().ToString() });
            return await db.SaveChangesAsync();
        });
        var before = await CountsAsync(user.Id);
        var profile = (await _admin.Client.GetFromJsonAsync<AdminUserProfileController.ProfileSnapshot>(Path(user.Id)))!;
        profile.Wallet.Should().Be(new AdminUserProfileController.WalletSnapshot(125, 8));
        profile.Plan.Tier.Should().Be(PlanTier.Pro);
        profile.Plan.UnlimitedEnergy.Should().BeTrue();
        profile.Energy!.Balance.Should().Be(7);
        profile.Energy.RefilledOn.Should().Be(DateOnly.FromDateTime(now.AddDays(-5)));
        (await _factory.WithDbAsync(db => db.EnergyAccounts.Where(a => a.UserId == user.Id).Select(a => a.Balance).SingleAsync())).Should().Be(7);
        (await CountsAsync(user.Id)).Should().Be(before);
        (await ReadAsync<AdminUserProfileController.Period>(user.Id, "plan-periods")).TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task LearningAndWalletHistory_AreCompleteStableAndScoped_AndPagingIsBounded()
    {
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(async db =>
        {
            var lesson = await db.Lessons.FirstAsync();
            var wallets = new[] { user, other }.Select(a => new Wallet { UserId = a.Id }).ToArray();
            db.Wallets.AddRange(wallets);
            for (int i = 0; i < 25; i++)
            {
                db.LessonAttempts.Add(new LessonAttempt { UserId = user.Id, LessonId = lesson.Id, CompletedAt = _factory.Clock.UtcNow, CorrectCount = i, TotalQuestions = 25, XpAwarded = i, DurationSeconds = 12, IsPassed = i > 10 });
                db.WalletTransactions.Add(new WalletTransaction { UserId = user.Id, WalletId = wallets[0].Id, Amount = i + 1, BalanceAfter = i + 1, Reason = WalletTransactionReason.AdminAdjustment, IdempotencyKey = Guid.NewGuid().ToString() });
            }
            db.LessonAttempts.Add(new LessonAttempt { UserId = other.Id, LessonId = lesson.Id });
            db.WalletTransactions.Add(new WalletTransaction { UserId = other.Id, WalletId = wallets[1].Id, Amount = 99, IdempotencyKey = Guid.NewGuid().ToString() });
            db.LessonAttempts.Add(new LessonAttempt { UserId = user.Id, LessonId = lesson.Id, IsDeleted = true });
            return await db.SaveChangesAsync();
        });
        foreach (string section in new[] { "learning", "wallet-transactions" })
        {
            var first = await ReadAsync<JsonElement>(user.Id, section, "?pageSize=20");
            var second = await ReadAsync<JsonElement>(user.Id, section, "?page=2&pageSize=20");
            first.TotalCount.Should().Be(25);
            first.TotalPages.Should().Be(2);
            first.Items.Should().HaveCount(20);
            second.Items.Should().HaveCount(5);
            var ids = first.Items.Concat(second.Items).Select(r => r.GetProperty("id").GetGuid()).ToArray();
            ids.Should().OnlyHaveUniqueItems();
            (await ReadAsync<JsonElement>(user.Id, section)).Items.Select(r => r.GetProperty("id").GetGuid()).Should().Equal(first.Items.Select(r => r.GetProperty("id").GetGuid()));
            var bounded = await ReadAsync<JsonElement>(user.Id, section, "?page=-20&pageSize=5000");
            bounded.Page.Should().Be(1);
            bounded.PageSize.Should().Be(100);
            bounded.Items.Should().HaveCount(25);
            (await ReadAsync<JsonElement>(user.Id, section, "?page=2147483647&pageSize=100")).Items.Should().BeEmpty();
            (await ReadAsync<JsonElement>(other.Id, section)).TotalCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task OtherHistories_ShowOwnedRecordsAndInboxState_WithoutLeakingAnotherUser()
    {
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        var now = _factory.Clock.UtcNow;
        await _factory.WithDbAsync(async db =>
        {
            var item = new ShopItem { Code = Guid.NewGuid().ToString(), Name = "Owned item", IsActive = false, Category = ShopItemCategory.Frame };
            db.ShopItems.Add(item);
            foreach (var account in new[] { user, other })
            {
                db.UserInventoryItems.Add(new UserInventoryItem { UserId = account.Id, ShopItemId = item.Id, Quantity = 2, ExpiresAtUtc = now.AddDays(-1) });
                db.EnergyTransactions.Add(new EnergyTransaction { UserId = account.Id, Amount = 5, BalanceAfter = 10, Reason = EnergyReason.AdminGrant, Note = "Support", IdempotencyKey = Guid.NewGuid().ToString() });
                db.DailyActivities.Add(new DailyActivity { UserId = account.Id, ActivityDateLocal = DateOnly.FromDateTime(now), XpEarned = 10, LessonsCompleted = 2, CardsReviewed = 3 });
                db.AiReports.Add(new AiReport { UserId = account.Id, AiText = "Reported text", AskedText = "Question", Reason = AiReportReason.Wrong, Source = AiReportSource.Explanation });
                db.NotificationLogs.Add(new NotificationLog { UserId = account.Id, Title = account.Email, Body = "Body", WasDeliveredPush = false, SentAtUtc = now, ReadAtUtc = now });
            }
            db.UserInventoryItems.Add(new UserInventoryItem { UserId = user.Id, ShopItemId = (await db.ShopItems.FirstAsync()).Id, Quantity = 0 });
            return await db.SaveChangesAsync();
        });
        var inventory = await ReadAsync<AdminUserProfileController.InventoryEntry>(user.Id, "inventory");
        inventory.TotalCount.Should().Be(1);
        inventory.Items.Single().Should().Match<AdminUserProfileController.InventoryEntry>(i => i.Quantity == 2 && !i.ShopItemActive && i.ExpiresAtUtc < now);
        (await ReadAsync<AdminUserProfileController.EnergyEntry>(user.Id, "energy-transactions")).Items.Single().Reason.Should().Be("AdminGrant");
        (await ReadAsync<AdminUserProfileController.ActivityEntry>(user.Id, "activity")).Items.Single().CardsReviewed.Should().Be(3);
        (await ReadAsync<AdminUserProfileController.AiReportEntry>(user.Id, "ai-reports")).Items.Single().Source.Should().Be("Explanation");
        var notification = (await ReadAsync<AdminUserProfileController.NotificationEntry>(user.Id, "notifications")).Items.Single();
        notification.Title.Should().Be(user.Email);
        notification.ReadAtUtc.Should().BeCloseTo(now, TimeSpan.FromMilliseconds(1));
        notification.WasDeliveredPush.Should().BeFalse();
    }

    [Fact]
    public async Task Reports_DistinguishReceivedAndSent_AndIncludeReviewedReports()
    {
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(async db =>
        {
            db.UserReports.AddRange(
                new UserReport { ReporterUserId = other.Id, ReportedUserId = user.Id, Reason = ReportReason.Harassment, Status = ReportStatus.ActionTaken, ReviewedByAdminId = _admin.Id, ReviewedAtUtc = _factory.Clock.UtcNow },
                new UserReport { ReporterUserId = user.Id, ReportedUserId = other.Id, Reason = ReportReason.Spam },
                new UserReport { ReporterUserId = other.Id, ReportedUserId = _admin.Id, Reason = ReportReason.Other });
            return await db.SaveChangesAsync();
        });
        var received = (await ReadAsync<AdminUserProfileController.ReportEntry>(user.Id, "reports")).Items.Single();
        received.ReportedUserId.Should().Be(user.Id);
        received.ReporterUserId.Should().Be(other.Id);
        received.Status.Should().Be("ActionTaken");
        received.ReviewedAtUtc.Should().NotBeNull();
        var sent = (await ReadAsync<AdminUserProfileController.ReportEntry>(user.Id, "reports", "?direction=sent")).Items.Single();
        sent.ReporterUserId.Should().Be(user.Id);
        sent.ReportedUserId.Should().Be(other.Id);
    }

    [Fact]
    public async Task Audit_AttributesDirectAndRelatedTargets_NotActorsOrMetadataSubstrings()
    {
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(async db =>
        {
            var report = new UserReport { ReporterUserId = other.Id, ReportedUserId = user.Id, IsDeleted = true };
            var ai = new AiReport { UserId = user.Id };
            var feed = new ActivityEvent { UserId = user.Id, DedupeKey = Guid.NewGuid().ToString() };
            var flag = new XpAnomalyFlag { UserId = user.Id, WeekKey = "2026-W01" };
            var order = new PaymentOrder { UserId = user.Id, Code = Guid.NewGuid().ToString()[..15], IdempotencyKey = Guid.NewGuid().ToString() };
            var payment = new PaymentEvent { OrderId = order.Id, Fingerprint = Guid.NewGuid().ToString(), SepayId = Guid.NewGuid().ToString() };
            db.AddRange(report, ai, feed, flag, order, payment);
            foreach (var (type, target) in new[] { ("User", user.Id), ("AppUser", user.Id), ("Wallet", user.Id), ("UserProfileStats", user.Id),
                ("UserReport", report.Id), ("AiReport", ai.Id), ("ActivityEvent", feed.Id), ("XpAnomalyFlag", flag.Id), ("PaymentOrder", order.Id), ("PaymentEvent", payment.Id) })
            {
                db.AuditLogs.Add(new AuditLog { ActorUserId = _admin.Id, EntityType = type, EntityId = target.ToString(), Action = "INCLUDED", MetadataJson = "{\"reason\":\"Support\"}" });
            }
            db.AuditLogs.AddRange(
                new AuditLog { ActorUserId = user.Id, EntityType = "User", EntityId = other.Id.ToString(), Action = "EXCLUDED_ACTOR" },
                new AuditLog { ActorUserId = _admin.Id, EntityType = "Course", EntityId = user.Id.ToString(), Action = "EXCLUDED_TYPE" },
                new AuditLog { ActorUserId = _admin.Id, EntityType = "User", EntityId = other.Id.ToString(), MetadataJson = JsonSerializer.Serialize(new { reason = user.Id.ToString() }), Action = "EXCLUDED_METADATA" });
            return await db.SaveChangesAsync();
        });
        var logs = await ReadAsync<AdminUserProfileController.AuditEntry>(user.Id, "audit", "?pageSize=100");
        logs.TotalCount.Should().Be(10);
        logs.Items.Should().OnlyContain(l => l.Action == "INCLUDED" && l.ActorUserId == _admin.Id);
        logs.Items.Should().OnlyContain(l => l.ActorName.Length > 0 && l.MetadataJson!.Contains("Support"));
    }
}
