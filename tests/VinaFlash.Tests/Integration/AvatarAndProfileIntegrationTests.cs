using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class AvatarAndProfileIntegrationTests : IClassFixture<VinaFlashApiFactory>
{
    private readonly VinaFlashApiFactory _factory;

    public AvatarAndProfileIntegrationTests(VinaFlashApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _factory.CreateClient();
        var email = $"avatar_{Guid.NewGuid():N}@vinaflash.vn";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, "StrongPass123", "Minh Anh"));
        registerRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    [Fact]
    public async Task ProfileAndWardrobe_ShouldAutoProvisionPrivateProfileAndSevenAvatarLayers()
    {
        var client = await CreateAuthenticatedClientAsync();

        var profile = await client.GetFromJsonAsync<CharacterProfileDto>("/api/profile/me");
        profile.Should().NotBeNull();
        profile!.Visibility.Should().Be(ProfileVisibility.Private);
        profile.Username.Should().StartWith("learner_");
        profile.FriendCode.Should().MatchRegex(@"^[A-Z2-9]{4}-[A-Z2-9]{4}$");

        var wardrobe = await client.GetFromJsonAsync<AvatarWardrobeDto>("/api/avatar/parts");
        wardrobe.Should().NotBeNull();
        wardrobe!.Parts.Select(p => p.Layer).Distinct().Should().HaveCount(7);
        wardrobe.Titles.Should().NotBeEmpty();
    }

    [Fact]
    public async Task UpdateAvatar_ShouldAllowFreePartsAndRejectUnownedShopPart()
    {
        var client = await CreateAuthenticatedClientAsync();

        // Mặc bộ đồ miễn phí hợp lệ -> 200 OK
        var okRes = await client.PutAsJsonAsync("/api/avatar/me", new UpdateAvatarRequest(
            BackgroundCode: "bg_mint",
            BodyCode: "body_polo_blue",
            FaceCode: "face_wink",
            HairCode: "hair_bob_brown",
            HatCode: "hat_cap_blue",
            AccessoryCode: "acc_glasses_round",
            FrameCode: "frame_green_leaf"));

        okRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await okRes.Content.ReadFromJsonAsync<AvatarConfigDto>();
        updated!.HatCode.Should().Be("hat_cap_blue");

        // Cố mặc Nón Lá VinaFlash (chưa mua ở Shop) -> 400 Bad Request
        var blockedRes = await client.PutAsJsonAsync("/api/avatar/me", new UpdateAvatarRequest(
            BackgroundCode: "bg_mint",
            BodyCode: "body_polo_blue",
            FaceCode: "face_wink",
            HairCode: "hair_bob_brown",
            HatCode: "hat_conical_vn",
            AccessoryCode: "acc_none",
            FrameCode: "frame_none"));

        blockedRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateProfile_ShouldFilterProfanityAndEnforceUniqueUsername()
    {
        var client1 = await CreateAuthenticatedClientAsync();
        var client2 = await CreateAuthenticatedClientAsync();

        // Tên chứa giả mạo Admin -> 400 Bad Request
        var badNameRes = await client1.PutAsJsonAsync("/api/profile/me",
            new UpdateProfileCustomizationRequest("Admin VinaFlash", "minh_anh_01", "title_learner", []));
        badNameRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // User 1 đổi username hợp lệ -> 200 OK
        string uniqueUsername = $"hocvien_{Guid.NewGuid():N}"[..16];
        var okRes = await client1.PutAsJsonAsync("/api/profile/me",
            new UpdateProfileCustomizationRequest("Nguyễn Minh Anh", uniqueUsername, "title_explorer", []));
        okRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var p1 = await okRes.Content.ReadFromJsonAsync<CharacterProfileDto>();
        p1!.DisplayName.Should().Be("Nguyễn Minh Anh");
        p1.Username.Should().Be(uniqueUsername);
        p1.SelectedTitleName.Should().Be("Nhà Thám Hiểm Ngôn Ngữ");

        // User 2 cố đổi trùng username của User 1 -> 409 Conflict
        var conflictRes = await client2.PutAsJsonAsync("/api/profile/me",
            new UpdateProfileCustomizationRequest("Trần Nam", uniqueUsername, "title_learner", []));
        conflictRes.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
}
