using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Feed;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed class FeedIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public FeedIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private sealed record TestUser(HttpClient Client, Guid UserId, string Username);

    private async Task<TestUser> CreateUserAsync(string displayName)
    {
        var client = _factory.CreateClient();
        string email = $"feed_{Guid.NewGuid():N}@vinaflash.vn";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", displayName));
        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var profile = await client.GetFromJsonAsync<CharacterProfileDto>("/api/profile/me");
        return new TestUser(client, profile!.UserId, profile.Username);
    }

    private async Task SeedActivityEventAsync(
        Guid userId,
        ActivityEventType type,
        string payloadJson,
        DateTime createdAtUtc)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.ActivityEvents.Add(new ActivityEvent
        {
            UserId = userId,
            EventType = type,
            PayloadJson = payloadJson,
            Visibility = ProfileVisibility.Public,
            DedupeKey = $"test:{userId:N}:{Guid.NewGuid():N}",
            CreatedAt = createdAtUtc,
            UpdatedAt = createdAtUtc
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Feed_ShouldFilterByPrivacy_AndHideImmediatelyOnBlock_AndPreventIdorReaction()
    {
        var actor = await CreateUserAsync("Minh Anh");
        var friend = await CreateUserAsync("Bạn Thân");
        var follower = await CreateUserAsync("Người Theo Dõi");

        // Kết bạn giữa actor & friend
        var sendRes = await friend.Client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(actor.UserId));
        var req = await sendRes.Content.ReadFromJsonAsync<FriendRequestDto>();
        await actor.Client.PostAsJsonAsync($"/api/friends/requests/{req!.FriendshipId}/respond", new RespondFriendRequestDto(true));

        // Follower chỉ follow actor (không phải bạn)
        await follower.Client.PostAsync($"/api/friends/{actor.UserId}/follow", null);

        // Seed 1 sự kiện của actor
        await SeedActivityEventAsync(actor.UserId, ActivityEventType.StreakMilestone, """{"streakDays":14}""", DateTime.UtcNow);

        // 1. Mặc định actor là Private & ShowActivityOnFeed = false -> friend không thấy, chính actor vẫn thấy
        var actorOwnFeed = await actor.Client.GetFromJsonAsync<FeedPageDto>("/api/feed");
        actorOwnFeed!.Items.Should().ContainSingle(i => i.ActorUserId == actor.UserId);
        Guid actorEventId = actorOwnFeed.Items[0].EventId;

        var friendFeedPrivate = await friend.Client.GetFromJsonAsync<FeedPageDto>("/api/feed");
        friendFeedPrivate!.Items.Should().NotContain(i => i.ActorUserId == actor.UserId);

        // IDOR: friend cố thả tim trực tiếp vào eventId đang private -> 404
        var idorReact = await friend.Client.PostAsJsonAsync($"/api/feed/{actorEventId}/reactions",
            new ToggleReactionRequest(ReactionType.Heart));
        idorReact.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 2. Actor bật FriendsOnly + ShowActivityOnFeed = true -> friend thấy (và CanSendGift == true), follower chưa thấy
        await actor.Client.PutAsJsonAsync("/api/friends/privacy",
            new PrivacySettingsDto(ProfileVisibility.FriendsOnly, true, ShowActivityOnFeed: true));

        var friendFeedAllowed = await friend.Client.GetFromJsonAsync<FeedPageDto>("/api/feed");
        friendFeedAllowed!.Items.Should().ContainSingle(i => i.EventId == actorEventId && i.CanSendGift);

        var followerFeedDenied = await follower.Client.GetFromJsonAsync<FeedPageDto>("/api/feed");
        followerFeedDenied!.Items.Should().NotContain(i => i.EventId == actorEventId);

        // 3. Actor bật Public -> follower thấy (CanSendGift == false vì không phải bạn bè)
        await actor.Client.PutAsJsonAsync("/api/friends/privacy",
            new PrivacySettingsDto(ProfileVisibility.Public, true, ShowActivityOnFeed: true));

        var followerFeedPublic = await follower.Client.GetFromJsonAsync<FeedPageDto>("/api/feed");
        followerFeedPublic!.Items.Should().ContainSingle(i => i.EventId == actorEventId && !i.CanSendGift);

        // 4. Actor chặn friend -> sự kiện biến mất ngay lập tức khỏi Feed của friend & không thể react
        await actor.Client.PostAsync($"/api/friends/{friend.UserId}/block", null);

        var friendFeedBlocked = await friend.Client.GetFromJsonAsync<FeedPageDto>("/api/feed");
        friendFeedBlocked!.Items.Should().NotContain(i => i.ActorUserId == actor.UserId);

        var blockedReact = await friend.Client.PostAsJsonAsync($"/api/feed/{actorEventId}/reactions",
            new ToggleReactionRequest(ReactionType.Fire));
        blockedReact.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Feed_ShouldFoldConsecutiveRepeatableEvents_AndPaginateStablyWithCursor()
    {
        var user = await CreateUserAsync("Học Viên Chăm Chỉ");
        var baseTime = DateTime.UtcNow.AddMinutes(-10);

        // 3 QuestCompleted trong vòng 20 phút -> gộp thành 1 thẻ (AggregatedCount == 3)
        await SeedActivityEventAsync(user.UserId, ActivityEventType.QuestCompleted, """{"title":"Nhiệm vụ 3"}""", baseTime);
        await SeedActivityEventAsync(user.UserId, ActivityEventType.QuestCompleted, """{"title":"Nhiệm vụ 2"}""", baseTime.AddMinutes(-5));
        await SeedActivityEventAsync(user.UserId, ActivityEventType.QuestCompleted, """{"title":"Nhiệm vụ 1"}""", baseTime.AddMinutes(-15));

        // Thêm 3 StreakMilestone riêng biệt (không gộp) để kiểm tra phân trang con trỏ (tổng 4 thẻ)
        await SeedActivityEventAsync(user.UserId, ActivityEventType.StreakMilestone, """{"streakDays":30}""", baseTime.AddHours(-2));
        await SeedActivityEventAsync(user.UserId, ActivityEventType.LeaguePromoted, """{"leagueName":"Vàng"}""", baseTime.AddHours(-3));
        await SeedActivityEventAsync(user.UserId, ActivityEventType.StreakMilestone, """{"streakDays":7}""", baseTime.AddHours(-4));

        // Trang 1 (pageSize = 2)
        var page1 = await user.Client.GetFromJsonAsync<FeedPageDto>("/api/feed?pageSize=2");
        page1.Should().NotBeNull();
        page1!.Items.Should().HaveCount(2);
        page1.Items[0].AggregatedCount.Should().Be(3);
        page1.Items[0].HeadlineText.Should().Contain("3 nhiệm vụ");
        page1.HasMore.Should().BeTrue();
        page1.NextCursor.Should().NotBeNullOrWhiteSpace();

        // Trang 2 (dùng NextCursor)
        var page2 = await user.Client.GetFromJsonAsync<FeedPageDto>($"/api/feed?pageSize=2&cursor={Uri.EscapeDataString(page1.NextCursor!)}");
        page2.Should().NotBeNull();
        page2!.Items.Should().HaveCount(2);

        // Không có EventId trùng lặp giữa 2 trang
        var allIds = page1.Items.Concat(page2.Items).Select(i => i.EventId).ToList();
        allIds.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task ToggleReaction_ShouldSwitchAndToggleOffIdempotently()
    {
        var user = await CreateUserAsync("Người Thả Tim");
        await SeedActivityEventAsync(user.UserId, ActivityEventType.BadgeUnlocked, """{"title":"Huy Hiệu Đầu Tiên"}""", DateTime.UtcNow);

        var feed = await user.Client.GetFromJsonAsync<FeedPageDto>("/api/feed");
        Guid eventId = feed!.Items[0].EventId;

        // 1. Thả tim -> Total = 1, MyReaction = Heart
        var r1 = await (await user.Client.PostAsJsonAsync($"/api/feed/{eventId}/reactions",
            new ToggleReactionRequest(ReactionType.Heart))).Content.ReadFromJsonAsync<ToggleReactionResponse>();
        r1!.TotalReactions.Should().Be(1);
        r1.MyReaction.Should().Be(ReactionType.Heart);

        // 2. Đổi sang lửa -> Total vẫn = 1, MyReaction = Fire
        var r2 = await (await user.Client.PostAsJsonAsync($"/api/feed/{eventId}/reactions",
            new ToggleReactionRequest(ReactionType.Fire))).Content.ReadFromJsonAsync<ToggleReactionResponse>();
        r2!.TotalReactions.Should().Be(1);
        r2.MyReaction.Should().Be(ReactionType.Fire);

        // 3. Bấm lại lửa -> Gỡ bỏ -> Total = 0, MyReaction = null
        var r3 = await (await user.Client.PostAsJsonAsync($"/api/feed/{eventId}/reactions",
            new ToggleReactionRequest(ReactionType.Fire))).Content.ReadFromJsonAsync<ToggleReactionResponse>();
        r3!.TotalReactions.Should().Be(0);
        r3.MyReaction.Should().BeNull();
    }
}
