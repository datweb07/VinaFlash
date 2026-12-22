using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class EconomyAndShopIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public EconomyAndShopIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"econ_{Guid.NewGuid():N}@vinaflash.vn";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", "Học Viên Kinh Tế"));
        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return (client, auth.User.Id);
    }

    [Fact]
    public async Task CompleteLesson_ShouldAwardCoinsAndGemsIntoImmutableLedger()
    {
        var (client, _) = await CreateAuthenticatedClientAsync();

        var courses = await client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses");
        var detail = await client.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{courses![0].Id}");
        var lesson1 = detail!.Units[0].Lessons[0];

        // Hoàn thành bài học 100% -> 10 xu cơ bản + 5 xu hoàn hảo + 15 xu mục tiêu ngày (24 XP >= 20 XP) = 30 xu
        // Đồng thời mở khóa các huy hiệu đầu tiên -> thưởng Kim cương
        var attemptRes = await client.PostAsJsonAsync("/api/progress/attempts", new SubmitLessonAttemptRequest(
            AttemptId: Guid.NewGuid(),
            LessonId: lesson1.Id,
            TotalQuestions: 8,
            CorrectCount: 8,
            WrongCount: 0,
            DurationSeconds: 45));

        attemptRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var attemptDto = await attemptRes.Content.ReadFromJsonAsync<LessonAttemptResultDto>();
        attemptDto.Should().NotBeNull();
        attemptDto!.CoinsAwarded.Should().Be(30);
        attemptDto.GemsAwarded.Should().BeGreaterThanOrEqualTo(0);

        var wallet = await client.GetFromJsonAsync<WalletDto>("/api/wallet");
        wallet.Should().NotBeNull();
        wallet!.Coins.Should().Be(30);
        wallet.CoinsEarnedToday.Should().Be(30);

        var txs = await client.GetFromJsonAsync<List<WalletTransactionDto>>("/api/wallet/transactions");
        txs.Should().NotBeNull();
        txs!.Where(t => t.Currency == CurrencyType.Coin).Sum(t => t.Amount).Should().Be(wallet.Coins);
    }

    [Fact]
    public async Task PurchaseShopItem_InsufficientBalance_ShouldReturn400AndNeverGoNegative()
    {
        var (client, _) = await CreateAuthenticatedClientAsync();

        var catalog = await client.GetFromJsonAsync<List<ShopItemDto>>("/api/shop");
        catalog.Should().NotBeNull();
        var streakFreeze = catalog!.Single(i => i.Code == "streak_freeze");

        // Số dư đang là 0 xu, cố mua Khiên bảo vệ chuỗi giá 200 xu
        var res = await client.PostAsJsonAsync("/api/shop/purchase",
            new PurchaseShopItemRequest(streakFreeze.Id, 1, Guid.NewGuid()));

        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var wallet = await client.GetFromJsonAsync<WalletDto>("/api/wallet");
        wallet!.Coins.Should().Be(0);

        var txs = await client.GetFromJsonAsync<List<WalletTransactionDto>>("/api/wallet/transactions");
        txs.Should().BeEmpty();
    }

    [Fact]
    public async Task PurchaseShopItem_DuplicateIdempotencyKey_ShouldDebitOnlyOnce()
    {
        var (client, userId) = await CreateAuthenticatedClientAsync();

        // Nạp đủ 300 xu qua IEconomyService phía server
        using (var scope = _factory.Services.CreateScope())
        {
            var economy = scope.ServiceProvider.GetRequiredService<IEconomyService>();
            var credit = await economy.CreditAsync(
                userId, CurrencyType.Coin, 300, WalletTransactionReason.AdminAdjustment,
                idempotencyKey: $"test_seed_dup:{userId:N}", enforceDailyCoinCap: false);
            credit.IsSuccess.Should().BeTrue();
        }

        var catalog = await client.GetFromJsonAsync<List<ShopItemDto>>("/api/shop");
        var streakFreeze = catalog!.Single(i => i.Code == "streak_freeze"); // 200 xu

        var sharedKey = Guid.NewGuid();
        var req = new PurchaseShopItemRequest(streakFreeze.Id, 1, sharedKey);

        var res1 = await client.PostAsJsonAsync("/api/shop/purchase", req);
        res1.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto1 = await res1.Content.ReadFromJsonAsync<PurchaseShopItemResponse>();
        dto1!.IsDuplicate.Should().BeFalse();
        dto1.Wallet.Coins.Should().Be(100);
        dto1.Item.OwnedQuantity.Should().Be(1);

        // Gửi lại đúng IdempotencyKey đó -> không trừ thêm, không cộng thêm đồ
        var res2 = await client.PostAsJsonAsync("/api/shop/purchase", req);
        res2.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto2 = await res2.Content.ReadFromJsonAsync<PurchaseShopItemResponse>();
        dto2!.IsDuplicate.Should().BeTrue();
        dto2.TransactionId.Should().Be(dto1.TransactionId);
        dto2.Wallet.Coins.Should().Be(100);
        dto2.Item.OwnedQuantity.Should().Be(1);
    }

    [Fact]
    public async Task PurchaseShopItem_ConcurrentRaceCondition_OnlyOnePurchaseShouldSucceed()
    {
        var (client1, userId) = await CreateAuthenticatedClientAsync();
        var client2 = _factory.CreateClient();
        client2.DefaultRequestHeaders.Authorization = client1.DefaultRequestHeaders.Authorization;

        // Nạp đúng 200 xu (chỉ đủ mua ĐÚNG 1 Khiên bảo vệ chuỗi giá 200 xu)
        using (var scope = _factory.Services.CreateScope())
        {
            var economy = scope.ServiceProvider.GetRequiredService<IEconomyService>();
            var credit = await economy.CreditAsync(
                userId, CurrencyType.Coin, 200, WalletTransactionReason.AdminAdjustment,
                idempotencyKey: $"test_seed_race:{userId:N}", enforceDailyCoinCap: false);
            credit.IsSuccess.Should().BeTrue();
        }

        var catalog = await client1.GetFromJsonAsync<List<ShopItemDto>>("/api/shop");
        var streakFreeze = catalog!.Single(i => i.Code == "streak_freeze");

        // Bắn 2 request mua ĐỒNG THỜI với 2 IdempotencyKey khác nhau
        var task1 = client1.PostAsJsonAsync("/api/shop/purchase",
            new PurchaseShopItemRequest(streakFreeze.Id, 1, Guid.NewGuid()));
        var task2 = client2.PostAsJsonAsync("/api/shop/purchase",
            new PurchaseShopItemRequest(streakFreeze.Id, 1, Guid.NewGuid()));

        var responses = await Task.WhenAll(task1, task2);

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.BadRequest).Should().Be(1);

        var wallet = await client1.GetFromJsonAsync<WalletDto>("/api/wallet");
        wallet!.Coins.Should().Be(0);
        wallet.StreakFreezeCount.Should().Be(1);
    }

    [Fact]
    public async Task OfflineSyncPushThenPull_ShouldReconcileServerAuthoritativeWallet()
    {
        var (client, _) = await CreateAuthenticatedClientAsync();

        var courses = await client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/courses");
        var detail = await client.GetFromJsonAsync<CourseDetailDto>($"/api/courses/{courses![0].Id}");
        var lesson1 = detail!.Units[0].Lessons[0];

        var now = DateTime.UtcNow;
        var offlineAttempt = new SyncLessonAttemptDto(
            Id: Guid.NewGuid(),
            LessonId: lesson1.Id,
            TotalQuestions: 8,
            CorrectCount: 7,
            WrongCount: 1,
            DurationSeconds: 50,
            XpAwarded: 9999, // Client giả mạo XP cao -> Server phải bỏ qua và tự tính lại!
            IsPassed: true,
            CompletedAt: now,
            CreatedAt: now,
            UpdatedAt: now,
            IsDeleted: false);

        var pushRes = await client.PostAsJsonAsync("/api/sync/push", new SyncPushRequest(
            Decks: [],
            Cards: [],
            ReviewLogs: [],
            LessonAttempts: [offlineAttempt]));

        pushRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var pushDto = await pushRes.Content.ReadFromJsonAsync<SyncPushResponse>();
        pushDto!.LessonAttemptsInserted.Should().Be(1);

        // Pull về phải chứa Wallet chính thức do server tính (10 xu hoàn thành bài, không tin payload client)
        var pullDto = await client.GetFromJsonAsync<SyncPullResponse>("/api/sync/pull");
        pullDto.Should().NotBeNull();
        pullDto!.Wallet.Should().NotBeNull();
        pullDto.Wallet!.Coins.Should().Be(10);
        pullDto.ProfileStats!.TotalXp.Should().BeLessThan(100);
    }
}
