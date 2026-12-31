using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

/// <summary>Các món nợ từ 1.6.0 và 1.7.0, trả ở bản 2.0.0.</summary>
public sealed class OldDebtsIntegrationTests(VinaFlashApiFactory factory) : IClassFixture<VinaFlashApiFactory>
{
    [Fact]
    public async Task Friends_AreFoundByDisplayName_UnlessTheProfileIsPrivate()
    {
        string name = $"Trần Thị {Guid.NewGuid().ToString("N")[..8]}";
        var (me, open, hidden) = (await factory.CreateAccountAsync(), await NamedAsync(name), await NamedAsync(name));
        (await open.Client.PutAsJsonAsync("/api/friends/privacy", new PrivacySettingsDto(ProfileVisibility.Public, true, true))).EnsureSuccessStatusCode();

        var found = await me.Client.GetFromJsonAsync<List<UserSearchResultDto>>($"/api/friends/search?q={Uri.EscapeDataString(name.ToLowerInvariant())}");
        found!.Select(u => u.UserId).Should().Equal(open.Id);
        found![0].DisplayName.Should().Be(name);
        found.Should().NotContain(u => u.UserId == hidden.Id, "hồ sơ Riêng tư chỉ tìm được bằng tên người dùng hoặc mã kết bạn");
    }

    [Fact]
    public async Task ALockedLearner_SeesWhy_ButOnlyWithTheRightPassword()
    {
        var (admin, target) = (await factory.CreateAccountAsync(admin: true), await factory.CreateAccountAsync());
        (await admin.Client.PostAsJsonAsync($"/api/admin/users/{target.Id}/lock", new { reason = "Dùng tên xúc phạm người khác" })).EnsureSuccessStatusCode();

        (await LoginAsync(target, TestAccounts.Password)).Should().Be(("ACCOUNT_LOCKED", "Tài khoản của bạn đã bị khóa. Lý do: Dùng tên xúc phạm người khác. Cần hỗ trợ thì bạn gửi góp ý trên trang web nhé."));
        (await LoginAsync(target, "SaiMatKhau1")).Message.Should().NotContain("xúc phạm");

        (await admin.Client.PostAsync($"/api/admin/users/{target.Id}/unlock", null)).EnsureSuccessStatusCode();
        (await admin.Client.PostAsync($"/api/admin/users/{target.Id}/lock", null)).EnsureSuccessStatusCode();
        (await LoginAsync(target, TestAccounts.Password)).Message.Should().NotContain("Lý do", "lý do của lần khóa trước không được hiện lại");
    }

    [Fact]
    public async Task ARevokedAdmin_IsOutAtOnce()
    {
        var (admin, second) = (await factory.CreateAccountAsync(admin: true), await factory.CreateAccountAsync(admin: true));
        (await second.Client.GetAsync("/api/admin/todo")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.Client.PutAsJsonAsync($"/api/admin/users/{second.Id}/role", new UpdateUserRoleRequest("User"))).EnsureSuccessStatusCode();
        ((int)(await second.Client.GetAsync("/api/admin/todo")).StatusCode).Should().BeOneOf(401, 403);
    }

    [Theory]
    [InlineData("image/png", "a.png", "<html><script>alert(1)</script></html>", HttpStatusCode.BadRequest)]
    [InlineData("image/png", "a.png", "\u0089PNG\r\n\u001a\n0000", HttpStatusCode.NoContent)]
    [InlineData("image/jpeg", "a.jpg", "\u0089PNG\r\n\u001a\n0000", HttpStatusCode.BadRequest)]
    [InlineData("audio/mpeg", "a.mp3", "ID3\u0003\u0000\u0000\u0000\u0000", HttpStatusCode.NoContent)]
    [InlineData("audio/mpeg", "a.mp3", "MZ\u0090\u0000 not music", HttpStatusCode.BadRequest)]
    public async Task AnUpload_MustBeWhatItSaysItIs(string type, string file, string content, HttpStatusCode expected)
    {
        var admin = await factory.CreateAccountAsync(admin: true);
        byte[] bytes = [.. content.Select(c => (byte)c)];
        var slot = await (await admin.Client.PostAsJsonAsync("/api/admin/media/presign", new PresignMediaRequest(file, type, bytes.Length))).Content.ReadFromJsonAsync<PresignMediaResponse>();
        using var body = new ByteArrayContent(bytes) { Headers = { ContentType = new MediaTypeHeaderValue(type) } };
        (await admin.Client.PutAsync(new Uri(slot!.UploadUrl).PathAndQuery, body)).StatusCode.Should().Be(expected);
    }

    private async Task<(string? Code, string? Message)> LoginAsync(TestAccount who, string password)
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(who.Email, password));
        var problem = await res.Content.ReadFromJsonAsync<ProblemDetails>();
        return (problem!.Title, problem.Detail);
    }

    private async Task<TestAccount> NamedAsync(string name)
    {
        var account = await factory.CreateAccountAsync();
        await factory.WithDbAsync(async db =>
        {
            (await db.Users.FindAsync(account.Id))!.DisplayName = name;
            return await db.SaveChangesAsync();
        });
        (await account.Client.GetAsync("/api/profile/me")).EnsureSuccessStatusCode();
        return account;
    }
}
