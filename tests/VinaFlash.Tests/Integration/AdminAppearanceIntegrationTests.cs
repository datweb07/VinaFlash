using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Xml.Linq;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Tests.Integration;

public sealed class AdminAppearanceIntegrationTests : IClassFixture<TimedAccountLockApiFactory>
{
    private readonly TimedAccountLockApiFactory _factory;
    private const string Reason = "Support profile moderation";
    private static string Path(Guid id) => $"/api/admin/users/{id}/profile";
    private static string Name() => $"student_{Guid.NewGuid():N}"[..24];
    private static UpdateAvatarRequest Basic() => new("bg_sky", "body_hoodie_green", "face_happy", "hair_short_dark", "hat_none", "acc_none", "frame_none");
    private static UpdateAvatarRequest Alternative() => new("bg_mint", "body_polo_blue", "face_wink", "hair_bob_brown", "hat_cap_blue", "acc_glasses_round", "frame_green_leaf");
    private static AdminAppearanceController.UserChange Change(string version, string? username = null, UpdateAvatarRequest? avatar = null, string? title = null,
        Guid? key = null, string reason = Reason) => new(reason, key ?? Guid.NewGuid(), version, username, avatar, title);
    private static AdminAppearanceController.CatalogChange Edit(AdminAppearanceController.CatalogEntry entry, bool? active = null, string? name = null) =>
        new(name ?? entry.Name, entry.Description, entry.SortOrder, active ?? entry.IsActive, Reason, Guid.NewGuid(), entry.Version);

    public AdminAppearanceIntegrationTests(TimedAccountLockApiFactory factory)
    {
        _factory = factory;
        _factory.Clock.UtcNow = AccountLockClock.NowMicroseconds();
    }

    private async Task<AdminAppearanceController.AppearanceSnapshot> Snapshot(TestAccount admin, Guid user) =>
        (await admin.Client.GetFromJsonAsync<AdminAppearanceController.AppearanceSnapshot>($"{Path(user)}/appearance"))!;
    private async Task<AdminAppearanceController.CatalogEntry> Catalog(TestAccount admin, string kind, string code) =>
        (await admin.Client.GetFromJsonAsync<List<AdminAppearanceController.CatalogEntry>>($"/api/admin/appearance/{kind}"))!.Single(p => p.Code == code);
    private static async Task<CharacterProfileDto> Initialize(TestAccount user) =>
        (await user.Client.GetFromJsonAsync<CharacterProfileDto>("/api/profile/me"))!;

    [Fact]
    public async Task AdminRead_IsReadOnly_AndSvgContainsOnlyVectorShapes()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var look = await Snapshot(admin, user.Id);
        look.ProfileInitialized.Should().BeFalse();
        look.Username.Should().BeEmpty();
        look.Parts.Select(p => p.Layer).Distinct().Should().HaveCount(7);
        look.Avatar.Should().Be(look.StoredAvatar);
        var svg = XDocument.Parse(look.AvatarSvg);
        svg.Root!.Name.LocalName.Should().Be("svg");
        svg.Descendants().Should().OnlyContain(e => new[] { "svg", "defs", "clipPath", "circle", "path" }.Contains(e.Name.LocalName));
        await _factory.WithDbAsync(async db =>
        {
            (await db.UserAvatars.AnyAsync(a => a.UserId == user.Id)).Should().BeFalse();
            (await db.UserProfileCustomizations.AnyAsync(p => p.UserId == user.Id)).Should().BeFalse();
            (await db.AuditLogs.AnyAsync(a => a.EntityId == user.Id.ToString())).Should().BeFalse();
            return 0;
        });
        (await admin.Client.GetAsync($"{Path(Guid.NewGuid())}/appearance")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AllEndpoints_RejectNonAdminsAndAnonymous()
    {
        var user = await _factory.CreateAccountAsync();
        foreach (var client in new[] { user.Client, _factory.CreateClient() })
        {
            var expected = client == user.Client ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
            (await client.GetAsync($"{Path(user.Id)}/appearance")).StatusCode.Should().Be(expected);
            (await client.PostAsJsonAsync($"{Path(user.Id)}/username", Change("version", Name()))).StatusCode.Should().Be(expected);
            (await client.PutAsJsonAsync($"{Path(user.Id)}/avatar", Change("version", avatar: Basic()))).StatusCode.Should().Be(expected);
            (await client.PostAsJsonAsync($"{Path(user.Id)}/avatar/reset", Change("version"))).StatusCode.Should().Be(expected);
            (await client.PutAsJsonAsync($"{Path(user.Id)}/title", Change("version"))).StatusCode.Should().Be(expected);
            foreach (var kind in new[] { "parts", "titles" })
            {
                (await client.GetAsync($"/api/admin/appearance/{kind}")).StatusCode.Should().Be(expected);
                (await client.PutAsJsonAsync($"/api/admin/appearance/{kind}/{Guid.NewGuid()}",
                    new AdminAppearanceController.CatalogChange("Choice", "", 1, true, Reason, Guid.NewGuid(), "version"))).StatusCode.Should().Be(expected);
            }
        }
    }

    [Fact]
    public async Task UsernameModeration_ChangesNativeProfile_BlocksReuse_AndPreservesPrivacyAndOwnership()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        var original = await Initialize(user);
        var previous = Name();
        (await user.Client.PutAsJsonAsync("/api/profile/me", new UpdateProfileCustomizationRequest("Minh Anh", previous, "title_explorer", [])))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        await _factory.WithDbAsync(async db =>
        {
            var p = await db.UserProfileCustomizations.SingleAsync(p => p.UserId == user.Id);
            p.Visibility = ProfileVisibility.Public;
            p.ShowActivityOnFeed = true;
            p.ShowStreakOnProfile = false;
            return await db.SaveChangesAsync();
        });
        var look = await Snapshot(admin, user.Id);
        var replacement = Name();
        var request = Change(look.Version, $"  {replacement.ToUpperInvariant()}  ", reason: $"  {Reason}  ");
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", request)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", request)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var profile = await Initialize(user);
        profile.Username.Should().Be(replacement);
        profile.DisplayName.Should().Be("Minh Anh");
        profile.FriendCode.Should().Be(original.FriendCode);
        profile.SelectedTitleCode.Should().Be("title_explorer");
        profile.Visibility.Should().Be(ProfileVisibility.Public);
        (await other.Client.GetFromJsonAsync<PublicUserProfileDto>($"/api/profiles/{replacement}"))!.Username.Should().Be(replacement);
        (await other.Client.GetAsync($"/api/profiles/{previous}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var rejected = await user.Client.PutAsJsonAsync("/api/profile/me", new UpdateProfileCustomizationRequest("Minh Anh", previous.ToUpperInvariant(), "title_explorer", []));
        rejected.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await rejected.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString().Should().Be("USERNAME_MODERATED");
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", Change((await Snapshot(admin, user.Id)).Version, previous)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await other.Client.PutAsJsonAsync("/api/profile/me", new UpdateProfileCustomizationRequest("Minh Anh", previous, "title_learner", [])))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var search = await admin.Client.GetFromJsonAsync<JsonElement>($"/api/admin/users?search={replacement}");
        search.GetProperty("totalCount").GetInt32().Should().Be(1);
        await _factory.WithDbAsync(async db =>
        {
            var p = await db.UserProfileCustomizations.SingleAsync(p => p.UserId == user.Id);
            p.ShowActivityOnFeed.Should().BeTrue();
            p.ShowStreakOnProfile.Should().BeFalse();
            (await db.UserInventoryItems.AnyAsync(i => i.UserId == user.Id)).Should().BeFalse();
            (await db.WalletTransactions.AnyAsync(t => t.UserId == user.Id)).Should().BeFalse();
            var audit = await db.AuditLogs.SingleAsync(a => a.Id == request.IdempotencyKey);
            audit.ActorUserId.Should().Be(admin.Id);
            using var metadata = JsonDocument.Parse(audit.MetadataJson!);
            metadata.RootElement.GetProperty("reason").GetString().Should().Be(Reason);
            metadata.RootElement.GetProperty("before").GetProperty("username").GetString().Should().Be(previous);
            metadata.RootElement.GetProperty("after").GetProperty("username").GetString().Should().Be(replacement);
            (await db.AuditLogs.CountAsync(a => a.EntityId == user.Id.ToString())).Should().Be(1);
            return 0;
        });
    }

    [Fact]
    public async Task UsernameAutoReplacement_InitializesPrivateProfile_WithNativeDefaultTitle()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var request = Change((await Snapshot(admin, user.Id)).Version);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", request)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", request)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var profile = await Initialize(user);
        profile.Username.Should().MatchRegex("^learner_[a-f0-9]{16}$");
        profile.Visibility.Should().Be(ProfileVisibility.Private);
        profile.SelectedTitleCode.Should().Be("title_learner");
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("name-with-dash")]
    [InlineData("bad name")]
    [InlineData("abcdefghijklmnopqrstuvwxyz")]
    [InlineData("admin")]
    public async Task InvalidUsername_IsRejectedWithoutAudit(string username)
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var look = await Snapshot(admin, user.Id);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", Change(look.Version, username))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Snapshot(admin, user.Id)).Version.Should().Be(look.Version);
        (await _factory.WithDbAsync(db => db.AuditLogs.AnyAsync(a => a.EntityId == user.Id.ToString()))).Should().BeFalse();
    }

    [Fact]
    public async Task UsernameUniqueness_IncludesSoftDeletedRowsAndNormalizedNames()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        var original = await Initialize(other);
        var request = Change((await Snapshot(admin, user.Id)).Version, original.Username.ToUpperInvariant());
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", request)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        await _factory.WithDbAsync(async db => { (await db.UserProfileCustomizations.SingleAsync(p => p.UserId == other.Id)).IsDeleted = true; return await db.SaveChangesAsync(); });
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", request)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task AvatarEditAndReset_UpdateAllSevenLayers_WithoutRevokingItems()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        await Initialize(user);
        var change = Change((await Snapshot(admin, user.Id)).Version, avatar: Alternative());
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/avatar", change)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/avatar", change)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await user.Client.GetFromJsonAsync<AvatarConfigDto>("/api/avatar/me"))!.HatCode.Should().Be("hat_cap_blue");
        var reset = Change((await Snapshot(admin, user.Id)).Version);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/avatar/reset", reset)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/avatar/reset", reset)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Snapshot(admin, user.Id)).Avatar.Should().Be(new AvatarConfigDto("bg_sky", "body_hoodie_green", "face_happy", "hair_short_dark", "hat_none", "acc_none", "frame_none"));
        var wardrobe = await user.Client.GetFromJsonAsync<AvatarWardrobeDto>("/api/avatar/parts");
        wardrobe!.Equipped.Should().Be((await Snapshot(admin, user.Id)).Avatar);
        (await user.Client.PutAsJsonAsync("/api/avatar/me", Alternative())).StatusCode.Should().Be(HttpStatusCode.OK);
        await _factory.WithDbAsync(async db =>
        {
            using var json = JsonDocument.Parse((await db.AuditLogs.SingleAsync(a => a.Id == reset.IdempotencyKey)).MetadataJson!);
            json.RootElement.GetProperty("before").GetProperty("hatCode").GetString().Should().Be("hat_cap_blue");
            json.RootElement.GetProperty("after").GetProperty("hatCode").GetString().Should().Be("hat_none");
            (await db.UserInventoryItems.AnyAsync(i => i.UserId == user.Id)).Should().BeFalse();
            return 0;
        });
    }

    [Fact]
    public async Task Titles_CanBeSelectedAndCleared_WithoutGrantingOwnership()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        await Initialize(user);
        var change = Change((await Snapshot(admin, user.Id)).Version, title: "title_explorer");
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/title", change)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Initialize(user)).SelectedTitleCode.Should().Be("title_explorer");
        var clear = Change((await Snapshot(admin, user.Id)).Version);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/title", clear)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/title", clear)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Initialize(user)).SelectedTitleCode.Should().BeNull();
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/title", Change((await Snapshot(admin, user.Id)).Version, title: "title_diligent_bee")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Initialize(user)).SelectedTitleCode.Should().BeNull();
    }

    [Fact]
    public async Task ShopChoices_RequirePositiveUnexpiredInventory_AndFallbackWhenRevoked()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        await Initialize(user);
        var avatar = Basic() with { HatCode = "hat_conical_vn" };
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/avatar", Change((await Snapshot(admin, user.Id)).Version, avatar: avatar)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var end = _factory.Clock.UtcNow.AddMinutes(5);
        await _factory.WithDbAsync(async db =>
        {
            foreach (var code in new[] { "avatar_conical_hat", "title_diligent_bee" })
                db.UserInventoryItems.Add(new UserInventoryItem { UserId = user.Id, ShopItemId = (await db.ShopItems.SingleAsync(s => s.Code == code)).Id, Quantity = 1, ExpiresAtUtc = end });
            return await db.SaveChangesAsync();
        });
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/avatar", Change((await Snapshot(admin, user.Id)).Version, avatar: avatar)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/title", Change((await Snapshot(admin, user.Id)).Version, title: "title_diligent_bee")))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var before = await Snapshot(admin, user.Id);
        before.Avatar.HatCode.Should().Be("hat_conical_vn");
        before.SelectedTitleName.Should().NotBeNull();
        _factory.Clock.UtcNow = end;
        var expired = await Snapshot(admin, user.Id);
        expired.StoredAvatar.HatCode.Should().Be("hat_conical_vn");
        expired.Avatar.HatCode.Should().Be("hat_none");
        expired.SelectedTitleCode.Should().Be("title_diligent_bee");
        expired.SelectedTitleName.Should().BeNull();
        expired.Parts.Single(p => p.Code == "hat_conical_vn").IsUnlocked.Should().BeFalse();
        expired.Titles.Single(t => t.Code == "title_diligent_bee").IsUnlocked.Should().BeFalse();
        (await Initialize(user)).Avatar.HatCode.Should().Be("hat_none");
        (await Initialize(user)).SelectedTitleCode.Should().BeNull();
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/avatar", Change(expired.Version, avatar: avatar))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _factory.WithDbAsync(db => db.UserInventoryItems.CountAsync(i => i.UserId == user.Id && i.Quantity == 1))).Should().Be(2);
    }

    [Fact]
    public async Task GlobalCatalogHideAndRestore_AffectsNativeAndSharedLookup_WithoutErasingSavedChoices()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        await Initialize(user);
        (await user.Client.PutAsJsonAsync("/api/avatar/me", Alternative())).StatusCode.Should().Be(HttpStatusCode.OK);
        (await user.Client.PutAsJsonAsync("/api/profile/me", new UpdateProfileCustomizationRequest("Minh Anh", Name(), "title_explorer", [])))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var part = await Catalog(admin, "parts", "hat_cap_blue");
        var title = await Catalog(admin, "titles", "title_explorer");
        var edit = Edit(part, active: false);
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{part.Id}", edit)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{part.Id}", edit)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/titles/{title.Id}", Edit(title, active: false))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var profile = await Initialize(user);
        profile.Avatar.HatCode.Should().Be("hat_none");
        profile.SelectedTitleCode.Should().BeNull();
        var snapshot = await Snapshot(admin, user.Id);
        snapshot.StoredAvatar.HatCode.Should().Be("hat_cap_blue");
        snapshot.SelectedTitleCode.Should().Be("title_explorer");
        var wardrobe = await user.Client.GetFromJsonAsync<AvatarWardrobeDto>("/api/avatar/parts");
        wardrobe!.Parts.Should().NotContain(p => p.Code == part.Code);
        wardrobe.Titles.Should().NotContain(t => t.Code == title.Code);
        await _factory.WithDbAsync(async db =>
        {
            (await db.LoadAvatarsAsync([user.Id], _factory.Clock.UtcNow, default))(user.Id).HatCode.Should().Be("hat_none");
            (await db.LoadTitlesAsync([user.Id], _factory.Clock.UtcNow, default))(user.Id).Code.Should().BeNull();
            return 0;
        });
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{part.Id}", Edit(await Catalog(admin, "parts", part.Code), active: true)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/titles/{title.Id}", Edit(await Catalog(admin, "titles", title.Code), active: true)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Initialize(user)).Avatar.HatCode.Should().Be(part.Code);
        (await Initialize(user)).SelectedTitleCode.Should().Be(title.Code);
    }

    [Fact]
    public async Task CatalogUpdates_AreAudited_AndKeepCodeAssetAndUnlockMappingsImmutable()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var part = await Catalog(admin, "parts", "body_polo_blue");
        var change = Edit(part, name: "Support polo") with { SortOrder = 123 };
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{part.Id}", change)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var updated = await Catalog(admin, "parts", part.Code);
        updated.Name.Should().Be(change.Name);
        updated.SortOrder.Should().Be(123);
        updated.AssetKey.Should().Be(part.AssetKey);
        updated.UnlockSource.Should().Be(part.UnlockSource);
        updated.ShopItemCode.Should().Be(part.ShopItemCode);
        await _factory.WithDbAsync(async db =>
        {
            using var json = JsonDocument.Parse((await db.AuditLogs.SingleAsync(a => a.Id == change.IdempotencyKey)).MetadataJson!);
            json.RootElement.GetProperty("before").GetProperty("name").GetString().Should().Be(part.Name);
            json.RootElement.GetProperty("after").GetProperty("name").GetString().Should().Be(change.Name);
            return 0;
        });
        var title = await Catalog(admin, "titles", "title_explorer");
        var titleChange = Edit(title, name: "Explorer") with { Description = "Updated title description", SortOrder = 321 };
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/titles/{title.Id}", titleChange)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Catalog(admin, "titles", title.Code)).Description.Should().Be(titleChange.Description);
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{part.Id}", Edit(updated, name: part.Name) with { SortOrder = part.SortOrder }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/titles/{title.Id}", Edit(await Catalog(admin, "titles", title.Code), name: title.Name) with { Description = title.Description, SortOrder = title.SortOrder }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DefaultsDeletedChoicesAndInvalidCatalogEdits_AreProtected()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        foreach (var (kind, code) in new[] { ("parts", "bg_sky"), ("titles", "title_learner") })
        {
            var entry = await Catalog(admin, kind, code);
            foreach (var request in new[] { Edit(entry, active: false), Edit(entry) with { Name = "" }, Edit(entry) with { SortOrder = -1 },
                Edit(entry) with { Name = new string('a', 121) }, Edit(entry) with { Reason = "bad" }, Edit(entry) with { IdempotencyKey = Guid.Empty } })
                (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/{kind}/{entry.Id}", request)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await Catalog(admin, kind, code)).Version.Should().Be(entry.Version);
        }
        var deleted = new AvatarPart { Code = $"deleted_{Guid.NewGuid():N}", Name = "Deleted", AssetKey = "none", Layer = AvatarLayerType.Hat, IsDeleted = true };
        await _factory.WithDbAsync(async db => { db.AvatarParts.Add(deleted); return await db.SaveChangesAsync(); });
        var row = await Catalog(admin, "parts", deleted.Code);
        row.IsDeleted.Should().BeTrue();
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{row.Id}", Edit(row, name: "Restored"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Replay_IsBoundToPayloadActorTargetAndOperation_AndStaleVersionsAreRejected()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var secondAdmin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        var look = await Snapshot(admin, user.Id);
        var change = Change(look.Version, Name());
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", change)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", change)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await secondAdmin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", change)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync($"{Path(other.Id)}/username", change)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", change with { Username = Name() })).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/avatar/reset", change)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", Change(look.Version, Name()))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        var entry = await Catalog(admin, "parts", "bg_mint");
        var edit = Edit(entry, name: "Mint support");
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{entry.Id}", edit)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{entry.Id}", edit)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{entry.Id}", Edit(entry, name: "Stale edit"))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await secondAdmin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{entry.Id}", edit)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ConcurrentIdenticalRequests_ApplyOnce_AndStaleLearnerWritesCannotUndoModeration()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        await Initialize(user);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stale = await db.UserProfileCustomizations.SingleAsync(p => p.UserId == user.Id);
        var change = Change((await Snapshot(admin, user.Id)).Version, Name());
        var replies = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", change)));
        replies.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NoContent);
        stale.Username = Name();
        stale.MarkUpdated(_factory.Clock.UtcNow);
        await FluentActions.Awaiting(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateConcurrencyException>();
        (await Snapshot(admin, user.Id)).Username.Should().Be(change.Username);
        (await _factory.WithDbAsync(d => d.AuditLogs.CountAsync(a => a.Id == change.IdempotencyKey))).Should().Be(1);
    }

    [Fact]
    public async Task AchievementChoices_RequireUnlockedBadge_AndFallbackAfterBadgeRemoval()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        await Initialize(user);
        var achievement = new Achievement { Code = $"appearance_{Guid.NewGuid():N}", Title = "Appearance badge", Description = "Test badge" };
        await _factory.WithDbAsync(async db =>
        {
            db.Achievements.Add(achievement);
            var part = await db.AvatarParts.SingleAsync(p => p.Code == "frame_green_leaf");
            part.UnlockSource = AvatarUnlockSource.Achievement;
            part.RequiredAchievementCode = achievement.Code;
            return await db.SaveChangesAsync();
        });
        var avatar = Basic() with { FrameCode = "frame_green_leaf" };
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/avatar", Change((await Snapshot(admin, user.Id)).Version, avatar: avatar)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var badge = new UserAchievement { UserId = user.Id, AchievementId = achievement.Id };
        await _factory.WithDbAsync(async db => { db.UserAchievements.Add(badge); return await db.SaveChangesAsync(); });
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/avatar", Change((await Snapshot(admin, user.Id)).Version, avatar: avatar)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Initialize(user)).Avatar.FrameCode.Should().Be("frame_green_leaf");
        await _factory.WithDbAsync(async db => { (await db.UserAchievements.SingleAsync(a => a.Id == badge.Id)).IsDeleted = true; return await db.SaveChangesAsync(); });
        (await Initialize(user)).Avatar.FrameCode.Should().Be("frame_none");
        await _factory.WithDbAsync(async db =>
        {
            var part = await db.AvatarParts.SingleAsync(p => p.Code == "frame_green_leaf");
            part.UnlockSource = AvatarUnlockSource.FreeDefault;
            part.RequiredAchievementCode = null;
            return await db.SaveChangesAsync();
        });
    }

    [Fact]
    public async Task ConcurrentUsernameCollisionAndCatalogReplay_DoNotCreateDuplicates()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var other = await _factory.CreateAccountAsync();
        var username = Name();
        var first = Change((await Snapshot(admin, user.Id)).Version, username);
        var second = Change((await Snapshot(admin, other.Id)).Version, username);
        var replies = await Task.WhenAll(admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", first),
            admin.Client.PostAsJsonAsync($"{Path(other.Id)}/username", second));
        replies.Count(r => r.StatusCode == HttpStatusCode.NoContent).Should().Be(1);
        replies.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(1);
        (await _factory.WithDbAsync(db => db.UserProfileCustomizations.CountAsync(p => p.Username == username))).Should().Be(1);
        var entry = await Catalog(admin, "parts", "bg_sunset");
        var edit = Edit(entry, name: "Sunset support");
        var changes = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{entry.Id}", edit)));
        changes.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NoContent);
        (await _factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.Id == edit.IdempotencyKey))).Should().Be(1);
        using var scope = _factory.Services.CreateScope();
        var staleDb = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stale = await staleDb.AvatarParts.SingleAsync(p => p.Id == entry.Id);
        (await admin.Client.PutAsJsonAsync($"/api/admin/appearance/parts/{entry.Id}", Edit(await Catalog(admin, "parts", entry.Code), name: entry.Name)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        stale.Name = "Stale overwrite";
        await FluentActions.Awaiting(() => staleDb.SaveChangesAsync()).Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task ResetUninitializedAvatar_IsIsolated_AndMissingOrWrongLayersAreRejected()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var look = await Snapshot(admin, user.Id);
        foreach (var avatar in new UpdateAvatarRequest?[] { null, Basic() with { BackgroundCode = "hat_none" }, Basic() with { BodyCode = "unknown" }, Basic() with { FaceCode = "" } })
            (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/avatar", Change(look.Version, avatar: avatar))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PutAsJsonAsync($"{Path(user.Id)}/title", Change(look.Version))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var reset = Change(look.Version);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/avatar/reset", reset)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/avatar/reset", reset)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var updated = await Snapshot(admin, user.Id);
        updated.ProfileInitialized.Should().BeFalse();
        updated.Avatar.HatCode.Should().Be("hat_none");
        (await _factory.WithDbAsync(db => db.UserProfileCustomizations.AnyAsync(p => p.UserId == user.Id))).Should().BeFalse();
        (await _factory.WithDbAsync(db => db.UserAvatars.CountAsync(p => p.UserId == user.Id))).Should().Be(1);
        (await _factory.WithDbAsync(db => db.AuditLogs.CountAsync(a => a.EntityId == user.Id.ToString()))).Should().Be(1);
    }

    [Fact]
    public async Task AnonymizedAccountsCannotBeModified_AndInvalidRequestsCannotInitializeProfiles()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var look = await Snapshot(admin, user.Id);
        foreach (var request in new[] { Change(look.Version, Name(), reason: "bad"), Change("", Name()), Change(look.Version, Name(), key: Guid.Empty) })
            (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/username", request)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync($"{Path(Guid.NewGuid())}/username", Change(look.Version, Name()))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        await _factory.WithDbAsync(async db => { db.UserPrivacyCompliances.Add(new UserPrivacyCompliance { UserId = user.Id, AnonymizedAtUtc = _factory.Clock.UtcNow }); return await db.SaveChangesAsync(); });
        foreach (var endpoint in new[] { "username", "avatar/reset" })
            (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/{endpoint}", Change(look.Version, Name()))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await _factory.WithDbAsync(db => db.UserProfileCustomizations.AnyAsync(p => p.UserId == user.Id))).Should().BeFalse();
        (await _factory.WithDbAsync(db => db.AuditLogs.AnyAsync(a => a.EntityId == user.Id.ToString()))).Should().BeFalse();
    }
}
