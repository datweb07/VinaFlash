using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class SocialIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public SocialIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private sealed record TestUser(HttpClient Client, Guid UserId, string Username, string FriendCode, string Email);

    private async Task<TestUser> CreateUserAsync(string displayName)
    {
        var client = _factory.CreateClient();
        string email = $"social_{Guid.NewGuid():N}@vinaflash.vn";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", displayName));
        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        // Kích hoạt auto-provision profile (mặc định Private)
        var profile = await client.GetFromJsonAsync<CharacterProfileDto>("/api/profile/me");
        profile.Should().NotBeNull();

        return new TestUser(client, profile!.UserId, profile.Username, profile.FriendCode, email);
    }

    [Fact]
    public async Task PublicProfile_ShouldRespectAllThreePrivacyLevelsAndStreakVisibility()
    {
        var owner = await CreateUserAsync("Chủ Hồ Sơ");
        var viewer = await CreateUserAsync("Người Xem");

        // 1. Mặc định là Private -> người lạ nhận 404
        var privateRes = await viewer.Client.GetAsync($"/api/profiles/{owner.Username}");
        privateRes.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Chính chủ tự xem hồ sơ của mình -> 200 OK
        var selfRes = await owner.Client.GetAsync($"/api/profiles/{owner.Username}");
        selfRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Chuyển sang FriendsOnly + tắt hiện streak -> người lạ vẫn 404
        var privacyRes = await owner.Client.PutAsJsonAsync("/api/friends/privacy",
            new PrivacySettingsDto(ProfileVisibility.FriendsOnly, ShowStreakOnProfile: false, ShowActivityOnFeed: false));
        privacyRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var strangerFriendsOnlyRes = await viewer.Client.GetAsync($"/api/profiles/{owner.Username}");
        strangerFriendsOnlyRes.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Kết bạn: viewer gửi lời mời -> owner chấp nhận
        var sendRes = await viewer.Client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(owner.UserId));
        sendRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var req = await sendRes.Content.ReadFromJsonAsync<FriendRequestDto>();

        var acceptRes = await owner.Client.PostAsJsonAsync($"/api/friends/requests/{req!.FriendshipId}/respond",
            new RespondFriendRequestDto(Accept: true));
        acceptRes.StatusCode.Should().Be(HttpStatusCode.OK);

        // Sau khi là bạn bè -> xem được FriendsOnly, nhưng CurrentStreak bị ẩn (null)
        var friendProfileRes = await viewer.Client.GetAsync($"/api/profiles/{owner.Username}");
        friendProfileRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var friendProfile = await friendProfileRes.Content.ReadFromJsonAsync<PublicUserProfileDto>();
        friendProfile!.IsFriend.Should().BeTrue();
        friendProfile.CurrentStreak.Should().BeNull();

        // 3. Chuyển sang Public + bật hiện streak -> người lạ thứ 3 xem được và thấy streak
        var thirdUser = await CreateUserAsync("Người Lạ");
        await owner.Client.PutAsJsonAsync("/api/friends/privacy",
            new PrivacySettingsDto(ProfileVisibility.Public, ShowStreakOnProfile: true, ShowActivityOnFeed: true));

        var publicRes = await thirdUser.Client.GetAsync($"/api/profiles/{owner.Username}");
        publicRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var publicProfile = await publicRes.Content.ReadFromJsonAsync<PublicUserProfileDto>();
        publicProfile!.IsFriend.Should().BeFalse();
        publicProfile.CurrentStreak.Should().NotBeNull();
    }

    [Fact]
    public async Task Suggestions_ShouldOnlyListPublicNonBlockedFriendsOfFriends()
    {
        var me = await CreateUserAsync("Tôi");
        var friend = await CreateUserAsync("Bạn chung");
        var open = await CreateUserAsync("Công khai");
        var hidden = await CreateUserAsync("Riêng tư");

        async Task BefriendAsync(TestUser from, TestUser to)
        {
            var sent = await from.Client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(to.UserId));
            var request = await sent.Content.ReadFromJsonAsync<FriendRequestDto>();
            (await to.Client.PostAsJsonAsync($"/api/friends/requests/{request!.FriendshipId}/respond",
                new RespondFriendRequestDto(true))).EnsureSuccessStatusCode();
        }

        async Task SetVisibilityAsync(TestUser user, ProfileVisibility visibility) =>
            (await user.Client.PutAsJsonAsync("/api/friends/privacy", new PrivacySettingsDto(visibility, true, true)))
                .EnsureSuccessStatusCode();

        await BefriendAsync(me, friend);
        await BefriendAsync(friend, open);
        await BefriendAsync(friend, hidden);
        await SetVisibilityAsync(open, ProfileVisibility.Public);
        await SetVisibilityAsync(hidden, ProfileVisibility.Private);

        var suggestions = await me.Client.GetFromJsonAsync<List<FriendSuggestionDto>>("/api/friends/suggestions");
        suggestions.Should().ContainSingle().Which.UserId.Should().Be(open.UserId);
        suggestions![0].MutualFriends.Should().Be(1);

        (await me.Client.PostAsync($"/api/friends/{open.UserId}/block", null)).EnsureSuccessStatusCode();
        (await me.Client.GetFromJsonAsync<List<FriendSuggestionDto>>("/api/friends/suggestions")).Should().BeEmpty();
    }

    [Fact]
    public async Task SearchUsers_ShouldFindByUsernameAndFriendCode_AndRejectEmailSearch()
    {
        var alice = await CreateUserAsync("Alice Nguyen");
        var bob = await CreateUserAsync("Bob Tran");

        // Tìm bằng email -> 400 BadRequest (chống dò email)
        var emailSearch = await alice.Client.GetAsync($"/api/friends/search?q={Uri.EscapeDataString(bob.Email)}");
        emailSearch.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Tìm bằng username -> thấy Bob
        var byUsername = await alice.Client.GetFromJsonAsync<List<UserSearchResultDto>>(
            $"/api/friends/search?q={Uri.EscapeDataString(bob.Username)}");
        byUsername.Should().ContainSingle(u => u.UserId == bob.UserId);

        // Tìm bằng mã kết bạn -> thấy Bob
        var byCode = await alice.Client.GetFromJsonAsync<List<UserSearchResultDto>>(
            $"/api/friends/search?q={Uri.EscapeDataString(bob.FriendCode)}");
        byCode.Should().ContainSingle(u => u.UserId == bob.UserId);
    }

    [Fact]
    public async Task AntiIdor_ShouldBlockSelfAccept_ThirdPartyRespond_AndBlockedUserSelfUnblock()
    {
        var userA = await CreateUserAsync("User A");
        var userB = await CreateUserAsync("User B");
        var attackerC = await CreateUserAsync("Attacker C");

        // A gửi lời mời tới B
        var sendRes = await userA.Client.PostAsJsonAsync("/api/friends/requests", new SendFriendRequestDto(userB.UserId));
        sendRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var req = await sendRes.Content.ReadFromJsonAsync<FriendRequestDto>();

        // IDOR 1: Người gửi A cố tự chấp nhận lời mời của chính mình -> 403 Forbidden
        var selfAccept = await userA.Client.PostAsJsonAsync($"/api/friends/requests/{req!.FriendshipId}/respond",
            new RespondFriendRequestDto(Accept: true));
        selfAccept.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // IDOR 2: Người thứ ba C đoán/lấy được friendshipId và cố accept -> 403 Forbidden
        var thirdPartyAccept = await attackerC.Client.PostAsJsonAsync($"/api/friends/requests/{req.FriendshipId}/respond",
            new RespondFriendRequestDto(Accept: true));
        thirdPartyAccept.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // IDOR 3: A chặn B -> B cố gọi DELETE /block để tự bỏ chặn -> 403 Forbidden
        var blockRes = await userA.Client.PostAsync($"/api/friends/{userB.UserId}/block", null);
        blockRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var victimUnblock = await userB.Client.DeleteAsync($"/api/friends/{userA.UserId}/block");
        victimUnblock.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BlockUser_ShouldHideProfilesBothWays_RemoveFollow_AndHideFromSearch()
    {
        var alice = await CreateUserAsync("Alice Public");
        var bob = await CreateUserAsync("Bob Public");

        // Cả 2 đều để Public
        await alice.Client.PutAsJsonAsync("/api/friends/privacy",
            new PrivacySettingsDto(ProfileVisibility.Public, true, true));
        await bob.Client.PutAsJsonAsync("/api/friends/privacy",
            new PrivacySettingsDto(ProfileVisibility.Public, true, true));

        // Alice follow Bob
        var followRes = await alice.Client.PostAsync($"/api/friends/{bob.UserId}/follow", null);
        followRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var bobBeforeBlock = await alice.Client.GetFromJsonAsync<PublicUserProfileDto>($"/api/profiles/{bob.Username}");
        bobBeforeBlock!.IsFollowing.Should().BeTrue();
        bobBeforeBlock.FollowersCount.Should().Be(1);

        // Alice chặn Bob
        var blockRes = await alice.Client.PostAsync($"/api/friends/{bob.UserId}/block", null);
        blockRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Ẩn hoàn toàn 2 chiều (đều trả 404 dù cả 2 là Public)
        (await alice.Client.GetAsync($"/api/profiles/{bob.Username}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.Client.GetAsync($"/api/profiles/{alice.Username}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Không xuất hiện trong tìm kiếm của nhau
        var searchFromAlice = await alice.Client.GetFromJsonAsync<List<UserSearchResultDto>>(
            $"/api/friends/search?q={Uri.EscapeDataString(bob.Username)}");
        searchFromAlice.Should().BeEmpty();

        var searchFromBob = await bob.Client.GetFromJsonAsync<List<UserSearchResultDto>>(
            $"/api/friends/search?q={Uri.EscapeDataString(alice.Username)}");
        searchFromBob.Should().BeEmpty();

        // Sau khi Alice bỏ chặn Bob -> Follow cũ đã bị gỡ (FollowersCount == 0)
        var unblockRes = await alice.Client.DeleteAsync($"/api/friends/{bob.UserId}/block");
        unblockRes.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var bobAfterUnblock = await alice.Client.GetFromJsonAsync<PublicUserProfileDto>($"/api/profiles/{bob.Username}");
        bobAfterUnblock!.IsFollowing.Should().BeFalse();
        bobAfterUnblock.FollowersCount.Should().Be(0);
    }

    [Fact]
    public async Task ReportUser_ShouldCreateReportAndRejectDuplicateWithin24Hours()
    {
        var reporter = await CreateUserAsync("Người Báo Cáo");
        var target = await CreateUserAsync("Người Bị Báo Cáo");

        var first = await reporter.Client.PostAsJsonAsync("/api/friends/reports",
            new CreateUserReportRequest(target.UserId, ReportReason.InappropriateName, "Tên hiển thị gây hiểu lầm"));
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var duplicate = await reporter.Client.PostAsJsonAsync("/api/friends/reports",
            new CreateUserReportRequest(target.UserId, ReportReason.Spam, "Gửi lại báo cáo"));
        duplicate.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
