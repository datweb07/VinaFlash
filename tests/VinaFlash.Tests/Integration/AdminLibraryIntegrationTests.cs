using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.RichContent;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class AdminLibraryIntegrationTests : IClassFixture<TimedAccountLockApiFactory>
{
    private readonly TimedAccountLockApiFactory _factory;
    private const string Reason = "Editorial update for learning library";
    private const string BasePath = "/api/admin/library";

    public AdminLibraryIntegrationTests(TimedAccountLockApiFactory factory)
    {
        _factory = factory;
        _factory.Clock.UtcNow = AccountLockClock.NowMicroseconds();
    }

    private static string UniqueSlug() => $"story-{Guid.NewGuid():N}"[..24];
    private static string UniqueWord() => $"word{Guid.NewGuid():N}"[..18];

    private static AdminLibraryController.StorySaveRequest StoryReq(
        string? slug,
        string title = "At the Cafe",
        bool isPublished = false,
        IReadOnlyList<StoryLineDto>? lines = null,
        IReadOnlyList<StoryQuestionDto>? questions = null,
        string? version = null,
        Guid? key = null) =>
        new(slug, title, "Ordering a drink", (int)CefrLevel.A1, "Everyday", true, 3, isPublished,
            lines ?? [new StoryLineDto("Ana", "Hello, one coffee please.", "Xin chào, cho một ly cà phê nhé.")],
            questions ?? [new StoryQuestionDto("What does Ana order?", ["Tea", "Coffee"], 1, "Ana gọi một ly cà phê.")],
            Reason, key ?? Guid.NewGuid(), version);

    [Fact]
    public async Task Endpoints_RejectAnonymousNonAdminAndMissingItems()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        foreach (var client in new[] { user.Client, _factory.CreateClient() })
        {
            var expected = client == user.Client ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
            (await client.GetAsync($"{BasePath}/stories")).StatusCode.Should().Be(expected);
            (await client.GetAsync($"{BasePath}/dictionary")).StatusCode.Should().Be(expected);
            (await client.GetAsync($"{BasePath}/spotlight")).StatusCode.Should().Be(expected);
            (await client.PostAsJsonAsync($"{BasePath}/stories", StoryReq(UniqueSlug()))).StatusCode.Should().Be(expected);
        }

        var missing = Guid.NewGuid();
        (await admin.Client.PutAsJsonAsync($"{BasePath}/stories/{missing}", StoryReq(null, version: "v1"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.PostAsJsonAsync($"{BasePath}/dictionary/{missing}/delete", new AdminLibraryController.DeleteRequest(Reason, Guid.NewGuid(), "v1"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.PostAsJsonAsync($"{BasePath}/spotlight/{missing}/delete", new AdminLibraryController.DeleteRequest(Reason, Guid.NewGuid(), "v1"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task StoryLifecycle_DraftPublishUnpublish_AffectsLearnerApi_WithAuditIdempotencyAndConcurrency()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var learner = await _factory.CreateAccountAsync();
        var slug = UniqueSlug();
        var createKey = Guid.NewGuid();
        var createReq = StoryReq(slug, title: "Morning Coffee", isPublished: false, key: createKey);

        // Cannot publish a story with zero lines
        (await admin.Client.PostAsJsonAsync($"{BasePath}/stories", StoryReq(UniqueSlug(), isPublished: true, lines: [])))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 1. Create draft + replay + key reuse + duplicate slug
        var res = await admin.Client.PostAsJsonAsync($"{BasePath}/stories", createReq);
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await res.Content.ReadFromJsonAsync<AdminLibraryController.StoryRow>())!;
        created.Slug.Should().Be(slug);
        created.IsPublished.Should().BeFalse();

        var replay = await admin.Client.PostAsJsonAsync($"{BasePath}/stories", createReq);
        replay.StatusCode.Should().Be(HttpStatusCode.Created);
        (await replay.Content.ReadFromJsonAsync<AdminLibraryController.StoryRow>())!.Id.Should().Be(created.Id);

        (await admin.Client.PostAsJsonAsync($"{BasePath}/stories", StoryReq(UniqueSlug(), key: createKey))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        var dup = await admin.Client.PostAsJsonAsync($"{BasePath}/stories", StoryReq(slug));
        dup.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await dup.Content.ReadAsStringAsync()).Should().Contain("LIBRARY_SLUG_EXISTS");

        // Draft must NOT appear to learner
        var draftLearnerStories = (await learner.Client.GetFromJsonAsync<List<StoryReadingSummaryDto>>("/api/content/stories"))!;
        draftLearnerStories.Should().NotContain(s => s.Id == created.Id);
        (await learner.Client.GetAsync($"/api/content/stories/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 2. Publish story -> immediately visible to learner
        var pubKey = Guid.NewGuid();
        var pubReq = StoryReq(slug, title: "Morning Coffee Published", isPublished: true, version: created.Version, key: pubKey);
        (await admin.Client.PutAsJsonAsync($"{BasePath}/stories/{created.Id}", pubReq)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"{BasePath}/stories/{created.Id}", pubReq)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Stale version -> 409 LIBRARY_CHANGED
        var stale = await admin.Client.PutAsJsonAsync($"{BasePath}/stories/{created.Id}", StoryReq(slug, title: "Stale", isPublished: true, version: created.Version));
        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await stale.Content.ReadAsStringAsync()).Should().Contain("LIBRARY_CHANGED");

        var publishedStories = (await learner.Client.GetFromJsonAsync<List<StoryReadingSummaryDto>>("/api/content/stories"))!;
        publishedStories.Should().Contain(s => s.Id == created.Id && s.Title == "Morning Coffee Published");
        var detail = (await learner.Client.GetFromJsonAsync<StoryReadingDetailDto>($"/api/content/stories/{created.Id}"))!;
        detail.Lines.Should().HaveCount(1);
        detail.Questions.Should().HaveCount(1);

        // 3. Unpublish -> hidden again from learner + audit verified
        var listed = (await admin.Client.GetFromJsonAsync<PagedResult<AdminLibraryController.StoryRow>>($"{BasePath}/stories?search={slug}"))!;
        var latest = listed.Items.Single(s => s.Id == created.Id);
        (await admin.Client.PutAsJsonAsync($"{BasePath}/stories/{created.Id}", StoryReq(slug, title: latest.Title, isPublished: false, version: latest.Version)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await learner.Client.GetAsync($"/api/content/stories/{created.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        await _factory.WithDbAsync(async db =>
        {
            var audit = await db.AuditLogs.SingleAsync(a => a.Id == pubKey);
            audit.Action.Should().Be("LIBRARY_STORY_UPDATE");
            using var meta = JsonDocument.Parse(audit.MetadataJson!);
            meta.RootElement.GetProperty("before").GetProperty("isPublished").GetBoolean().Should().BeFalse();
            meta.RootElement.GetProperty("after").GetProperty("isPublished").GetBoolean().Should().BeTrue();
            return 0;
        });
    }

    [Fact]
    public async Task DictionaryAndSpotlight_CrudImmediatelyReflectsInLearnerApi()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var learner = await _factory.CreateAccountAsync();

        // --- Dictionary ---
        var word = UniqueWord();
        var dictCreate = new AdminLibraryController.DictionarySaveRequest(word, "/test/", "noun", "từ thử nghiệm", "A test word.", "Một từ thử nghiệm.", (int)CefrLevel.A1, Reason, Guid.NewGuid(), null);
        var dictRes = await admin.Client.PostAsJsonAsync($"{BasePath}/dictionary", dictCreate);
        dictRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var dictRow = (await dictRes.Content.ReadFromJsonAsync<AdminLibraryController.DictionaryRow>())!;

        // Duplicate word rejected
        var dupWord = await admin.Client.PostAsJsonAsync($"{BasePath}/dictionary", dictCreate with { Word = word.ToUpperInvariant(), IdempotencyKey = Guid.NewGuid() });
        dupWord.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await dupWord.Content.ReadAsStringAsync()).Should().Contain("LIBRARY_WORD_EXISTS");

        // Learner can look up word immediately
        var lookup = (await learner.Client.GetFromJsonAsync<DictionaryLookupDto>($"/api/content/dictionary?word={word}"))!;
        lookup.MeaningVi.Should().Be("từ thử nghiệm");

        // Update word -> reflected immediately
        (await admin.Client.PutAsJsonAsync($"{BasePath}/dictionary/{dictRow.Id}",
            dictCreate with { MeaningVi = "nghĩa mới", IdempotencyKey = Guid.NewGuid(), Version = dictRow.Version }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await learner.Client.GetFromJsonAsync<DictionaryLookupDto>($"/api/content/dictionary?word={word}"))!.MeaningVi.Should().Be("nghĩa mới");

        // Soft delete -> learner gets 404
        var refreshedDict = (await admin.Client.GetFromJsonAsync<PagedResult<AdminLibraryController.DictionaryRow>>($"{BasePath}/dictionary?search={word}"))!.Items.Single();
        (await admin.Client.PostAsJsonAsync($"{BasePath}/dictionary/{dictRow.Id}/delete",
            new AdminLibraryController.DeleteRequest(Reason, Guid.NewGuid(), refreshedDict.Version)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await learner.Client.GetAsync($"/api/content/dictionary?word={word}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // --- Daily Spotlight ---
        var featureDate = new DateOnly(2099, 6, 15);
        var spotCreate = new AdminLibraryController.SpotlightSaveRequest(featureDate, false, "resilient", "/rɪˈzɪljənt/",
            "kiên cường", "She is resilient.", "Cô ấy rất kiên cường.", "Dùng để khen sự bền bỉ.", (int)CefrLevel.B1, Reason, Guid.NewGuid(), null);
        var spotRes = await admin.Client.PostAsJsonAsync($"{BasePath}/spotlight", spotCreate);
        spotRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var spotRow = (await spotRes.Content.ReadFromJsonAsync<AdminLibraryController.SpotlightRow>())!;

        // Same date & kind rejected with LIBRARY_DATE_EXISTS
        var dupSpot = await admin.Client.PostAsJsonAsync($"{BasePath}/spotlight", spotCreate with { Expression = "other", IdempotencyKey = Guid.NewGuid() });
        dupSpot.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await dupSpot.Content.ReadAsStringAsync()).Should().Contain("LIBRARY_DATE_EXISTS");

        // Update + soft delete
        (await admin.Client.PutAsJsonAsync($"{BasePath}/spotlight/{spotRow.Id}",
            spotCreate with { MeaningVi = "bền bỉ, kiên cường", IdempotencyKey = Guid.NewGuid(), Version = spotRow.Version }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var refreshedSpot = (await admin.Client.GetFromJsonAsync<PagedResult<AdminLibraryController.SpotlightRow>>($"{BasePath}/spotlight?search=resilient"))!.Items.Single(s => s.Id == spotRow.Id);
        refreshedSpot.MeaningVi.Should().Be("bền bỉ, kiên cường");
        (await admin.Client.PostAsJsonAsync($"{BasePath}/spotlight/{spotRow.Id}/delete",
            new AdminLibraryController.DeleteRequest(Reason, Guid.NewGuid(), refreshedSpot.Version)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await admin.Client.GetFromJsonAsync<PagedResult<AdminLibraryController.SpotlightRow>>($"{BasePath}/spotlight?search=resilient"))!
            .Items.Should().NotContain(s => s.Id == spotRow.Id);
    }
}
