using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using EnglishFlash.Application.DTOs;
using EnglishFlash.Domain.Enums;
using FluentAssertions;

namespace EnglishFlash.Tests.Integration;

public sealed class ApiIntegrationTests : IClassFixture<EnglishFlashApiFactory>
{
    private readonly EnglishFlashApiFactory _factory;

    public ApiIntegrationTests(EnglishFlashApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsOkWithoutAuth()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AuthFlow_RegisterMeRoleCheckRefreshAndReuseDetection_WorksEndToEnd()
    {
        using var client = _factory.CreateClient();
        var email = $"user_{Guid.NewGuid():N}@example.com";

        // 1. Register
        var regResponse = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", "Sinh Vien IT"));
        regResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await regResponse.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();
        auth!.AccessToken.Should().NotBeNullOrWhiteSpace();
        auth.RefreshToken.Should().NotBeNullOrWhiteSpace();
        auth.User.Roles.Should().Contain("User");

        // 2. Call /api/auth/me with Bearer token
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var meResponse = await client.GetAsync("/api/auth/me");
        meResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var profile = await meResponse.Content.ReadFromJsonAsync<UserProfileDto>();
        profile!.Email.Should().Be(email);

        // 3. Admin-only endpoint returns 403 Forbidden for normal User
        var adminResponse = await client.GetAsync("/api/auth/admin-ping");
        adminResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 4. Refresh token rotation
        var refresh1 = await client.PostAsJsonAsync("/api/auth/refresh",
            new RefreshTokenRequest(auth.RefreshToken));
        refresh1.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotated = await refresh1.Content.ReadFromJsonAsync<AuthResponse>();
        rotated!.RefreshToken.Should().NotBe(auth.RefreshToken);

        // 5. Reusing old revoked refresh token triggers reuse detection (401)
        var reuseResponse = await client.PostAsJsonAsync("/api/auth/refresh",
            new RefreshTokenRequest(auth.RefreshToken));
        reuseResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 6. Newly issued refresh token was also revoked due to reuse detection
        var afterReuse = await client.PostAsJsonAsync("/api/auth/refresh",
            new RefreshTokenRequest(rotated.RefreshToken));
        afterReuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AntiIdor_UserBCannotAccessOrModifyUserADeckAndCard()
    {
        using var clientA = await CreateAuthenticatedClientAsync();
        using var clientB = await CreateAuthenticatedClientAsync();

        var deckRes = await clientA.PostAsJsonAsync("/api/decks", new CreateDeckRequest("Private Deck A", "Secret", 15));
        deckRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var deckA = await deckRes.Content.ReadFromJsonAsync<DeckDto>();

        var cardRes = await clientA.PostAsJsonAsync("/api/cards",
            new CreateCardRequest(deckA!.Id, "encapsulation", "tính đóng gói", null, null, null));
        cardRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var cardA = await cardRes.Content.ReadFromJsonAsync<CardDto>();

        // User B thử đọc, sửa, xóa Deck và Card của User A -> đều trả 404 NotFound
        (await clientB.GetAsync($"/api/decks/{deckA.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await clientB.DeleteAsync($"/api/decks/{deckA.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await clientB.GetAsync($"/api/cards/{cardA!.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await clientB.DeleteAsync($"/api/cards/{cardA.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ReviewAndStatsFlow_UpdatesSm2AndReturnsAccurateStats()
    {
        using var client = await CreateAuthenticatedClientAsync();

        var deck = await (await client.PostAsJsonAsync("/api/decks", new CreateDeckRequest("IELTS", null, 10)))
            .Content.ReadFromJsonAsync<DeckDto>();

        var card = await (await client.PostAsJsonAsync("/api/cards",
            new CreateCardRequest(deck!.Id, "resilient", "kiên cường", "/rɪˈzɪl.jənt/", null, null)))
            .Content.ReadFromJsonAsync<CardDto>();

        // Lấy hàng đợi ôn tập -> phải có card mới tạo
        var queue = await client.GetFromJsonAsync<List<CardDto>>($"/api/reviews/queue/{deck.Id}");
        queue.Should().ContainSingle(c => c.Id == card!.Id);

        // Chấm điểm Good
        var reviewRes = await client.PostAsJsonAsync("/api/reviews", new SubmitReviewRequest(card!.Id, ReviewRating.Good));
        reviewRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var reviewResult = await reviewRes.Content.ReadFromJsonAsync<ReviewResultDto>();
        reviewResult!.RepetitionCount.Should().Be(1);
        reviewResult.IntervalDays.Should().Be(1);

        // Kiểm tra thống kê
        var stats = await client.GetFromJsonAsync<StatsOverviewDto>("/api/reviews/stats?days=7");
        stats.Should().NotBeNull();
        stats!.Summary.ReviewedTodayCount.Should().Be(1);
        stats.Summary.CurrentStreakDays.Should().Be(1);
        stats.Summary.RetentionRatePercent.Should().Be(100.0);
        stats.DailyActivity.Should().HaveCount(7);
    }

    [Fact]
    public async Task SyncPullPush_ResolvesConflictsWithLastWriteWins()
    {
        using var client = await CreateAuthenticatedClientAsync();
        var deckId = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var t1 = DateTime.UtcNow.AddMinutes(-10);
        var t2 = DateTime.UtcNow.AddMinutes(-5);
        var staleTime = DateTime.UtcNow.AddMinutes(-20);

        // 1. Client push bộ thẻ & thẻ offline lần đầu
        var push1 = await client.PostAsJsonAsync("/api/sync/push", new SyncPushRequest(
            Decks: [new SyncDeckDto(deckId, "Offline Deck v1", null, 20, t1, t2, false)],
            Cards: [new SyncCardDto(cardId, deckId, "latency", "độ trễ", null, null, null, 0, 0, 2.5, null, null, t1, t2, false)],
            ReviewLogs: []));
        push1.StatusCode.Should().Be(HttpStatusCode.OK);
        var push1Result = await push1.Content.ReadFromJsonAsync<SyncPushResponse>();
        push1Result!.DecksUpserted.Should().Be(1);
        push1Result.CardsUpserted.Should().Be(1);

        // 2. Client khác gửi bản cũ hơn (staleTime < t2) -> server giữ bản mới hơn
        var pushStale = await client.PostAsJsonAsync("/api/sync/push", new SyncPushRequest(
            Decks: [new SyncDeckDto(deckId, "Stale Name", null, 20, t1, staleTime, false)],
            Cards: [],
            ReviewLogs: []));
        var staleResult = await pushStale.Content.ReadFromJsonAsync<SyncPushResponse>();
        staleResult!.ConflictsResolvedByServer.Should().Be(1);
        staleResult.DecksUpserted.Should().Be(0);

        // 3. Pull về kiểm tra tên vẫn là "Offline Deck v1"
        var pull = await client.GetFromJsonAsync<SyncPullResponse>("/api/sync/pull");
        pull!.Decks.Should().ContainSingle(d => d.Id == deckId && d.Name == "Offline Deck v1");
    }

    [Fact]
    public async Task CsvExportAndImport_TransfersCardsBetweenDecks()
    {
        using var client = await CreateAuthenticatedClientAsync();

        var deckA = await (await client.PostAsJsonAsync("/api/decks", new CreateDeckRequest("Source Deck", null, 20)))
            .Content.ReadFromJsonAsync<DeckDto>();
        var deckB = await (await client.PostAsJsonAsync("/api/decks", new CreateDeckRequest("Target Deck", null, 20)))
            .Content.ReadFromJsonAsync<DeckDto>();

        await client.PostAsJsonAsync("/api/cards",
            new CreateCardRequest(deckA!.Id, "idempotent", "lũy đẳng, lặp lại không đổi", "/ˌaɪ.demˈpəʊ.tənt/", "PUT is idempotent.", "API"));

        var csvBytes = await client.GetByteArrayAsync($"/api/decks/{deckA.Id}/export-csv");

        using var form = new MultipartFormDataContent();
        using var fileContent = new ByteArrayContent(csvBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileContent, "file", "export.csv");

        var importRes = await client.PostAsync($"/api/decks/{deckB!.Id}/import-csv", form);
        importRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var importResult = await importRes.Content.ReadFromJsonAsync<CsvImportResultDto>();
        importResult!.ImportedCount.Should().Be(1);
        importResult.SkippedCount.Should().Be(0);

        var targetCards = await client.GetFromJsonAsync<PagedResult<CardDto>>($"/api/cards?deckId={deckB.Id}");
        targetCards!.Items.Should().ContainSingle(c => c.FrontText == "idempotent" && c.BackText == "lũy đẳng, lặp lại không đổi");
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"test_{Guid.NewGuid():N}@example.com";
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", "Tester"));
        res.EnsureSuccessStatusCode();
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }
}
