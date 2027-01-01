using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;

namespace VinaFlash.Tests.Integration;

public sealed class AdminSyncDataIntegrationTests : IClassFixture<TimedAccountLockApiFactory>
{
    private readonly TimedAccountLockApiFactory _factory;
    private const string Reason = "Support synced flashcard recovery";
    private static string Path(Guid userId) => $"/api/admin/users/{userId}/profile/decks";

    public AdminSyncDataIntegrationTests(TimedAccountLockApiFactory factory)
    {
        _factory = factory;
        _factory.Clock.UtcNow = AccountLockClock.NowMicroseconds();
    }

    [Fact]
    public async Task RejectsAnonymousNonAdminAndMissingUserOrDeck()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();

        (await _factory.CreateClient().GetAsync(Path(user.Id))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await user.Client.GetAsync(Path(user.Id))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.Client.GetAsync(Path(Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.GetAsync($"{Path(user.Id)}/{Guid.NewGuid()}/cards")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task EditRestoreSoftDelete_PropagatesViaSyncPull_BlocksFutureClockClientOverwrite_AndPreservesSm2()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var learner = await _factory.CreateAccountAsync();
        var deckId = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var now = _factory.Clock.UtcNow;
        var futureSkew = now.AddMinutes(15);

        // 1. Learner pushes deck + card with a future-skewed device clock -> server clamps to serverNow
        var pushRes = await learner.Client.PostAsJsonAsync("/api/sync/push", new SyncPushRequest(
            Decks: [new SyncDeckDto(deckId, "Travel Vocab", "Original desc", 20, now.AddMinutes(-5), futureSkew, false)],
            Cards: [new SyncCardDto(cardId, deckId, "boarding pass", "thẻ lên máy bay", "/ˈbɔːr.dɪŋ pæs/", "Show your boarding pass.", "gate", 4, 12, 2.6, now.AddDays(12), now, now.AddMinutes(-5), futureSkew, false)],
            ReviewLogs: []));
        pushRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Admin inspects synced decks & cards
        var overview = (await admin.Client.GetFromJsonAsync<AdminSyncDataController.SyncOverview>(Path(learner.Id)))!;
        overview.ActiveDeckCount.Should().Be(1);
        overview.ActiveCardCount.Should().Be(1);
        var deck = overview.Decks.Items.Single(d => d.Id == deckId);
        deck.UpdatedAt.Should().BeOnOrBefore(now.AddSeconds(1));

        var cardsPage = (await admin.Client.GetFromJsonAsync<PagedResult<AdminSyncDataController.CardRow>>($"{Path(learner.Id)}/{deckId}/cards"))!;
        var card = cardsPage.Items.Single(c => c.Id == cardId);
        card.RepetitionCount.Should().Be(4);
        card.IntervalDays.Should().Be(12);

        // 3. Admin edits deck & card (with idempotency replay + stale version check)
        var pullCursor = _factory.Clock.UtcNow;
        _factory.Clock.UtcNow = pullCursor.AddSeconds(2);

        var deckEditKey = Guid.NewGuid();
        var deckEditReq = new AdminSyncDataController.UpdateDeckRequest("Travel Fixed", "Cleaned description", 25, Reason, deckEditKey, deck.Version);
        (await admin.Client.PutAsJsonAsync($"{Path(learner.Id)}/{deckId}", deckEditReq)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"{Path(learner.Id)}/{deckId}", deckEditReq)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Reusing key with different payload -> 409 SYNC_KEY_REUSED
        (await admin.Client.PutAsJsonAsync($"{Path(learner.Id)}/{deckId}", deckEditReq with { Name = "Other" })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        // Stale version -> 409 SYNC_DATA_CHANGED
        (await admin.Client.PutAsJsonAsync($"{Path(learner.Id)}/{deckId}", deckEditReq with { Name = "Stale", IdempotencyKey = Guid.NewGuid() })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        var cardEditReq = new AdminSyncDataController.UpdateCardRequest("boarding pass", "thẻ lên tàu bay", "/ˈbɔːr.dɪŋ pæs/", "Keep your boarding pass.", "updated", Reason, Guid.NewGuid(), card.Version);
        (await admin.Client.PutAsJsonAsync($"{Path(learner.Id)}/{deckId}/cards/{cardId}", cardEditReq)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 4. Stale / future-skewed client push MUST NOT overwrite admin edits!
        var overwriteAttempt = await learner.Client.PostAsJsonAsync("/api/sync/push", new SyncPushRequest(
            Decks: [new SyncDeckDto(deckId, "Client Stale Overwrite", null, 20, now.AddMinutes(-5), futureSkew, false)],
            Cards: [new SyncCardDto(cardId, deckId, "old front", "old back", null, null, null, 1, 1, 2.5, null, null, now.AddMinutes(-5), futureSkew, false)],
            ReviewLogs: []));
        var overwriteBody = (await overwriteAttempt.Content.ReadFromJsonAsync<SyncPushResponse>())!;
        overwriteBody.DecksUpserted.Should().Be(0);
        overwriteBody.CardsUpserted.Should().Be(0);
        overwriteBody.ConflictsResolvedByServer.Should().Be(2);

        // 5. Learner sync pull receives admin edits with SM-2 schedule preserved
        var pull = (await learner.Client.GetFromJsonAsync<SyncPullResponse>($"/api/sync/pull?sinceUtc={Uri.EscapeDataString(pullCursor.ToString("O"))}"))!;
        pull.Decks.Should().ContainSingle(d => d.Id == deckId && d.Name == "Travel Fixed" && d.DailyNewCardLimit == 25);
        pull.Cards.Should().ContainSingle(c => c.Id == cardId && c.BackText == "thẻ lên tàu bay" && c.RepetitionCount == 4 && c.IntervalDays == 12);

        // 6. Soft-delete card & deck -> restoring card while deck is deleted is blocked -> restore deck with RestoreCards=true restores both!
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddSeconds(2);
        var deck2 = (await admin.Client.GetFromJsonAsync<AdminSyncDataController.SyncOverview>(Path(learner.Id)))!.Decks.Items.Single(d => d.Id == deckId);
        var card2 = (await admin.Client.GetFromJsonAsync<PagedResult<AdminSyncDataController.CardRow>>($"{Path(learner.Id)}/{deckId}/cards"))!.Items.Single(c => c.Id == cardId);

        (await admin.Client.PostAsJsonAsync($"{Path(learner.Id)}/{deckId}/cards/{cardId}/state",
            new AdminSyncDataController.CardStateRequest(true, Reason, Guid.NewGuid(), card2.Version))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(learner.Id)}/{deckId}/state",
            new AdminSyncDataController.DeckStateRequest(true, false, Reason, Guid.NewGuid(), deck2.Version))).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var deletedCard = (await admin.Client.GetFromJsonAsync<PagedResult<AdminSyncDataController.CardRow>>($"{Path(learner.Id)}/{deckId}/cards?status=deleted"))!.Items.Single();
        var orphanRestore = await admin.Client.PostAsJsonAsync($"{Path(learner.Id)}/{deckId}/cards/{cardId}/state",
            new AdminSyncDataController.CardStateRequest(false, Reason, Guid.NewGuid(), deletedCard.Version));
        orphanRestore.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await orphanRestore.Content.ReadAsStringAsync()).Should().Contain("SYNC_DECK_DELETED");

        var beforeRestoreCursor = _factory.Clock.UtcNow;
        _factory.Clock.UtcNow = beforeRestoreCursor.AddSeconds(2);
        var deletedDeck = (await admin.Client.GetFromJsonAsync<AdminSyncDataController.SyncOverview>($"{Path(learner.Id)}?status=deleted"))!.Decks.Items.Single();
        var restoreKey = Guid.NewGuid();
        (await admin.Client.PostAsJsonAsync($"{Path(learner.Id)}/{deckId}/state",
            new AdminSyncDataController.DeckStateRequest(false, RestoreCards: true, Reason, restoreKey, deletedDeck.Version)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var pullRestored = (await learner.Client.GetFromJsonAsync<SyncPullResponse>($"/api/sync/pull?sinceUtc={Uri.EscapeDataString(beforeRestoreCursor.ToString("O"))}"))!;
        pullRestored.Decks.Should().ContainSingle(d => d.Id == deckId && !d.IsDeleted);
        pullRestored.Cards.Should().ContainSingle(c => c.Id == cardId && !c.IsDeleted);

        await _factory.WithDbAsync(async db =>
        {
            var audit = await db.AuditLogs.SingleAsync(a => a.Id == restoreKey);
            audit.Action.Should().Be("USER_DECK_RESTORE");
            using var meta = JsonDocument.Parse(audit.MetadataJson!);
            meta.RootElement.GetProperty("restoredCards").GetInt32().Should().Be(1);
            return 0;
        });
    }

    [Fact]
    public async Task AnonymizedUser_CannotModifySyncedDecks()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        await _factory.WithDbAsync(async db =>
        {
            db.UserPrivacyCompliances.Add(new UserPrivacyCompliance { UserId = user.Id, AnonymizedAtUtc = _factory.Clock.UtcNow });
            return await db.SaveChangesAsync();
        });

        var res = await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/{Guid.NewGuid()}",
            new AdminSyncDataController.UpdateDeckRequest("Name", null, 20, Reason, Guid.NewGuid(), "v1"));
        res.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await res.Content.ReadAsStringAsync()).Should().Contain("SYNC_USER_ANONYMIZED");
    }
}
