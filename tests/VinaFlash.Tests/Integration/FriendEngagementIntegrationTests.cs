using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class FriendEngagementIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public FriendEngagementIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private sealed record TestUser(HttpClient Client, Guid UserId, string Username);

    private async Task<TestUser> CreateUserAsync(string displayName)
    {
        var client = _factory.CreateClient();
        string email = $"engage_{Guid.NewGuid():N}@vinaflash.vn";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", displayName));
        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var profile = await client.GetFromJsonAsync<CharacterProfileDto>("/api/profile/me");
        return new TestUser(client, profile!.UserId, profile.Username);
    }

    private async Task MakeFriendsAsync(TestUser a, TestUser b)
    {
        var send = await a.Client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(b.UserId));
        var req = await send.Content.ReadFromJsonAsync<FriendRequestDto>();
        await b.Client.PostAsJsonAsync($"/api/friends/requests/{req!.FriendshipId}/respond", new RespondFriendRequestDto(true));
    }

    private async Task MakeAccountMatureWithCoinsAsync(Guid userId, int coins)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var economy = scope.ServiceProvider.GetRequiredService<IEconomyService>();

        var user = await db.Users.FirstAsync(u => u.Id == userId);
        user.CreatedAt = DateTime.UtcNow.AddDays(-5);

        var lessonId = await db.Lessons.AsNoTracking().Select(l => l.Id).FirstAsync();
        db.LessonAttempts.Add(new LessonAttempt
        {
            UserId = userId,
            LessonId = lessonId,
            TotalQuestions = 5,
            CorrectCount = 5,
            WrongCount = 0,
            DurationSeconds = 30,
            XpAwarded = 20,
            IsPassed = true,
            CompletedAt = DateTime.UtcNow.AddHours(-2)
        });
        await db.SaveChangesAsync();

        await economy.CreditAsync(
            userId, CurrencyType.Coin, coins, WalletTransactionReason.AdminAdjustment,
            idempotencyKey: $"seed_test_coins:{userId:N}:{Guid.NewGuid():N}",
            enforceDailyCoinCap: false);
    }

    [Fact]
    public async Task Gifts_ShouldBlockAltAccounts_EnforceIdempotencyAndPairLimit_AndPreventIdorOpen()
    {
        var sender = await CreateUserAsync("Người Gửi");
        var receiver = await CreateUserAsync("Người Nhận");
        await MakeFriendsAsync(sender, receiver);

        // 1. Tài khoản mới tạo (< 24h, chưa học bài nào) cố gửi quà -> 400 ACCOUNT_TOO_NEW
        var altRes = await sender.Client.PostAsJsonAsync("/api/friends/gifts/send",
            new SendGiftRequest(receiver.UserId, "gift_lucky_coins", "msg_keep_going", $"idemp_{Guid.NewGuid():N}"));
        altRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 2. Nâng tuổi tài khoản + 1 bài học pass + 200 Xu
        await MakeAccountMatureWithCoinsAsync(sender.UserId, 200);

        string idempKey = $"gift_{Guid.NewGuid():N}";
        var send1 = await sender.Client.PostAsJsonAsync("/api/friends/gifts/send",
            new SendGiftRequest(receiver.UserId, "gift_lucky_coins", "msg_congrats", idempKey));
        send1.StatusCode.Should().Be(HttpStatusCode.OK);
        var gift = await send1.Content.ReadFromJsonAsync<GiftInboxItemDto>();
        gift!.RewardAmount.Should().Be(20);

        var walletAfterSend = await sender.Client.GetFromJsonAsync<WalletDto>("/api/wallet");
        walletAfterSend!.Coins.Should().Be(170); // 200 - 30

        // 3. Replay cùng IdempotencyKey -> 200 OK nhưng KHÔNG trừ xu lần 2
        var replay = await sender.Client.PostAsJsonAsync("/api/friends/gifts/send",
            new SendGiftRequest(receiver.UserId, "gift_lucky_coins", "msg_congrats", idempKey));
        replay.StatusCode.Should().Be(HttpStatusCode.OK);
        var walletAfterReplay = await sender.Client.GetFromJsonAsync<WalletDto>("/api/wallet");
        walletAfterReplay!.Coins.Should().Be(170);

        // 4. Gửi thêm món quà khác tới cùng 1 bạn trong ngày -> 400 PAIR_DAILY_LIMIT
        var secondSameDay = await sender.Client.PostAsJsonAsync("/api/friends/gifts/send",
            new SendGiftRequest(receiver.UserId, "gift_cheer_coffee", "msg_good_luck", $"gift_{Guid.NewGuid():N}"));
        secondSameDay.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 5. IDOR: người gửi cố mở hộp quà của người nhận -> 404 NotFound
        var idorOpen = await sender.Client.PostAsync($"/api/friends/gifts/{gift.GiftId}/open", null);
        idorOpen.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 6. Người nhận mở quà -> nhận 20 Xu, mở lại lần 2 idempotent (không cộng 2 lần)
        var open1 = await receiver.Client.PostAsync($"/api/friends/gifts/{gift.GiftId}/open", null);
        open1.StatusCode.Should().Be(HttpStatusCode.OK);
        var opened = await open1.Content.ReadFromJsonAsync<OpenGiftResponseDto>();
        opened!.IsAlreadyOpened.Should().BeFalse();
        opened.Wallet.Coins.Should().Be(20);

        var open2 = await receiver.Client.PostAsync($"/api/friends/gifts/{gift.GiftId}/open", null);
        var openedAgain = await open2.Content.ReadFromJsonAsync<OpenGiftResponseDto>();
        openedAgain!.IsAlreadyOpened.Should().BeTrue();
        openedAgain.Wallet.Coins.Should().Be(20);
    }

    [Fact]
    public async Task FriendStreakNudge_ShouldEnforceCooldown()
    {
        var a = await CreateUserAsync("Bạn A");
        var b = await CreateUserAsync("Bạn B");
        await MakeFriendsAsync(a, b);

        var nudge1 = await a.Client.PostAsync($"/api/friends/streaks/{b.UserId}/nudge", null);
        nudge1.StatusCode.Should().Be(HttpStatusCode.OK);

        // Nhắc lại ngay lập tức -> 400 NUDGE_COOLDOWN
        var nudge2 = await a.Client.PostAsync($"/api/friends/streaks/{b.UserId}/nudge", null);
        nudge2.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task FriendsQuest_ShouldTrackBothPartners_ClaimIndependentlyAndBlockIdor()
    {
        var a = await CreateUserAsync("Partner A");
        var b = await CreateUserAsync("Partner B");
        var stranger = await CreateUserAsync("Stranger C");
        await MakeFriendsAsync(a, b);

        var startRes = await a.Client.PostAsync($"/api/friends/quests/{b.UserId}/start", null);
        startRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var quest = await startRes.Content.ReadFromJsonAsync<FriendsQuestDto>();
        quest!.TargetXp.Should().Be(200);

        // Ghi nhận XP của cả 2 người (120 + 90 = 210 >= 200)
        using (var scope = _factory.Services.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<IFriendEngagementService>();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            await svc.RecordStudyForFriendStreaksAndQuestsAsync(a.UserId, today, 120);
            await svc.RecordStudyForFriendStreaksAndQuestsAsync(b.UserId, today, 90);
        }

        // IDOR: người lạ C cố nhận thưởng -> 403 Forbidden
        var idorClaim = await stranger.Client.PostAsync($"/api/friends/quests/{quest.QuestId}/claim", null);
        idorClaim.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Partner A nhận thưởng -> +40 Xu, +5 Kim cương; nhận lần 2 idempotent
        var claimA1 = await (await a.Client.PostAsync($"/api/friends/quests/{quest.QuestId}/claim", null))
            .Content.ReadFromJsonAsync<ClaimFriendsQuestResponseDto>();
        claimA1!.IsAlreadyClaimed.Should().BeFalse();
        claimA1.CoinsAwarded.Should().Be(40);
        claimA1.GemsAwarded.Should().Be(5);

        var claimA2 = await (await a.Client.PostAsync($"/api/friends/quests/{quest.QuestId}/claim", null))
            .Content.ReadFromJsonAsync<ClaimFriendsQuestResponseDto>();
        claimA2!.IsAlreadyClaimed.Should().BeTrue();
        claimA2.Wallet.Coins.Should().Be(40);

        // Partner B vẫn nhận thưởng độc lập thành công
        var claimB = await (await b.Client.PostAsync($"/api/friends/quests/{quest.QuestId}/claim", null))
            .Content.ReadFromJsonAsync<ClaimFriendsQuestResponseDto>();
        claimB!.IsAlreadyClaimed.Should().BeFalse();
        claimB.Wallet.Coins.Should().Be(40);
        claimB.Wallet.Gems.Should().Be(5);
    }
}
