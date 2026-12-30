using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Identity;

namespace VinaFlash.Tests.Integration;

public sealed class GoogleSignInTests : IClassFixture<VinaFlashApiFactory>
{
    private const string ClientId = "thu-nghiem.apps.googleusercontent.com";

    /// <summary>Google giả: đổi mã nào cũng trả thẻ của người đang đặt trong <see cref="Claims"/>.</summary>
    private sealed class FakeGoogle : HttpMessageHandler
    {
        public Dictionary<string, string> Claims { get; } = [];
        public string Issuer { get; set; } = "https://accounts.google.com";
        public string Audience { get; set; } = ClientId;
        public DateTime Expires { get; set; } = DateTime.UtcNow.AddHours(1);
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string Sent { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Sent = await request.Content!.ReadAsStringAsync(ct);
            var token = new JwtSecurityToken(Issuer, Audience, Claims.Select(c => new Claim(c.Key, c.Value)), expires: Expires);
            object body = Status == HttpStatusCode.OK ? new { id_token = new JwtSecurityTokenHandler().WriteToken(token) } : new { error = "invalid_client" };
            return new HttpResponseMessage(Status) { Content = JsonContent.Create(body) };
        }
    }

    private readonly VinaFlashApiFactory _factory;
    private readonly FakeGoogle _google = new();

    public GoogleSignInTests(VinaFlashApiFactory factory) => _factory = factory;

    private WebApplicationFactory<Program> App() => _factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
    {
        services.Configure<GoogleSignInOptions>(o => (o.ClientId, o.ClientSecret) = (ClientId, "bi-mat"));
        services.AddHttpClient<IGoogleSignInService, GoogleSignInService>().ConfigurePrimaryHttpMessageHandler(() => _google);
    }));

    private static HttpClient Browser(WebApplicationFactory<Program> app) => app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private string Be(string? email = null, string name = "Lan Anh", string? subject = null)
    {
        email ??= $"gg_{Guid.NewGuid():N}@gmail.com";
        (_google.Claims["sub"], _google.Claims["email"], _google.Claims["name"], _google.Claims["email_verified"]) = (subject ?? Guid.NewGuid().ToString("N"), email, name, "true");
        return email;
    }

    private static Dictionary<string, string> QueryOf(Uri url) => QueryHelpers.ParseQuery(url.Query).ToDictionary(q => q.Key, q => q.Value.ToString());

    /// <summary>Đi hết phần trong trình duyệt, trả về địa chỉ mà app nhận được.</summary>
    private async Task<Uri> ThroughBrowserAsync(HttpClient client, GoogleProof proof, string to = "vinaflash")
    {
        var start = await client.GetAsync($"/api/auth/google/start?challenge={proof.Challenge}&to={to}");
        start.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var sent = QueryOf(start.Headers.Location!);
        _google.Claims.TryAdd("nonce", "");
        if (_google.Claims["nonce"] != "sai") _google.Claims["nonce"] = sent["nonce"];
        var back = await client.GetAsync($"/api/auth/google/callback?state={sent["state"]}&code=ma-google");
        back.StatusCode.Should().Be(HttpStatusCode.Redirect);
        return back.Headers.Location!;
    }

    private async Task<HttpResponseMessage> SignInAsync(HttpClient client)
    {
        var proof = GoogleProof.Create();
        string code = QueryOf(await ThroughBrowserAsync(client, proof))["code"];
        return await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInRequest(code, proof.Verifier));
    }

    private static async Task<string> TitleAsync(HttpResponseMessage response)
    {
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        UserMessageMapper.IsReadable(problem.Detail!).Should().BeTrue("app chỉ hiện nguyên văn câu dễ hiểu");
        return problem.Title!;
    }

    [Fact]
    public async Task WithoutKeys_ItIsHiddenAndRefused()
    {
        var client = Browser(_factory);

        (await client.GetFromJsonAsync<AuthFeaturesDto>("/api/auth/features"))!.Google.Should().BeFalse();
        (await client.GetAsync($"/api/auth/google/start?challenge={GoogleProof.Create().Challenge}&to=vinaflash")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ANewPerson_GetsAnAccount_AndComesBackToTheSameOne()
    {
        using var app = App();
        var client = Browser(app);
        string email = Be();

        (await client.GetFromJsonAsync<AuthFeaturesDto>("/api/auth/features"))!.Google.Should().BeTrue();
        var first = (await (await SignInAsync(client)).Content.ReadFromJsonAsync<AuthResponse>())!;
        var second = (await (await SignInAsync(client)).Content.ReadFromJsonAsync<AuthResponse>())!;

        (first.IsNew, second.IsNew).Should().Be((true, false));
        (first.User.Email, first.User.DisplayName).Should().Be((email, "Lan Anh"));
        second.User.Id.Should().Be(first.User.Id);
        _google.Sent.Should().Contain("client_secret=bi-mat").And.Contain("%2Fapi%2Fauth%2Fgoogle%2Fcallback");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", second.AccessToken);
        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(second.RefreshToken))).StatusCode.Should().Be(HttpStatusCode.OK);
        var change = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("x", "BrandNew123"));
        (await change.Content.ReadAsStringAsync()).Should().Contain("Google");
    }

    [Fact]
    public async Task ANameThatPretendsToBeStaff_IsReplaced()
    {
        using var app = App();
        Be(name: "Admin VinaFlash");

        (await (await SignInAsync(Browser(app))).Content.ReadFromJsonAsync<AuthResponse>())!.User.DisplayName.Should().Be("Người học");
    }

    [Fact]
    public async Task AnEmailThatAlreadyHasAPassword_IsLinkedOnlyWithThatPassword()
    {
        using var app = App();
        var client = Browser(app);
        var account = await _factory.CreateAccountAsync();
        Be(account.Email);
        var proof = GoogleProof.Create();
        string code = QueryOf(await ThroughBrowserAsync(client, proof))["code"];
        Task<HttpResponseMessage> Try(string? password) => client.PostAsJsonAsync("/api/auth/google", new GoogleSignInRequest(code, proof.Verifier, password));

        var asked = await Try(null);
        asked.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await TitleAsync(asked)).Should().Be(GoogleSignInService.NeedsPassword);
        (await Try("SaiMatKhau1")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await (await Try(TestAccounts.Password)).Content.ReadFromJsonAsync<AuthResponse>())!.User.Id.Should().Be(account.Id);
        (await Try(TestAccounts.Password)).StatusCode.Should().Be(HttpStatusCode.BadRequest, "mã chỉ dùng một lần");
        (await SignInAsync(client)).StatusCode.Should().Be(HttpStatusCode.OK, "đã nối thì không hỏi mật khẩu nữa");
    }

    [Fact]
    public async Task GuessingThePassword_StopsAfterAFewTries()
    {
        using var app = App();
        var client = Browser(app);
        Be((await _factory.CreateAccountAsync()).Email);
        var proof = GoogleProof.Create();
        string code = QueryOf(await ThroughBrowserAsync(client, proof))["code"];

        for (int i = 1; i <= GoogleSignInService.MaxPasswordTries; i++)
        {
            (await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInRequest(code, proof.Verifier, "SaiMatKhau1")))
                .StatusCode.Should().Be(i < GoogleSignInService.MaxPasswordTries ? HttpStatusCode.Conflict : HttpStatusCode.BadRequest);
        }

        (await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInRequest(code, proof.Verifier, TestAccounts.Password))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AdminsAndLockedAccounts_CannotComeInThroughGoogle()
    {
        using var app = App();
        var client = Browser(app);

        Be((await _factory.CreateAccountAsync(admin: true)).Email);
        var refused = await SignInAsync(client);
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await TitleAsync(refused)).Should().Be(GoogleSignInService.Refused);

        // Nối Google trước rồi mới thành quản trị viên hay bị khóa thì cũng không vào được nữa
        foreach (bool admin in new[] { true, false })
        {
            Be();
            var auth = (await (await SignInAsync(client)).Content.ReadFromJsonAsync<AuthResponse>())!;
            using (var scope = app.Services.CreateScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
                var user = (await users.FindByIdAsync(auth.User.Id.ToString()))!;
                if (admin)
                {
                    await users.AddToRoleAsync(user, AppRoles.Admin);
                }
                else
                {
                    user.IsLocked = true;
                    await users.UpdateAsync(user);
                }
            }

            (await SignInAsync(client)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task ACodeWithoutItsSecret_IsWorthless()
    {
        using var app = App();
        var client = Browser(app);
        Be();
        var proof = GoogleProof.Create();
        string code = QueryOf(await ThroughBrowserAsync(client, proof))["code"];

        (await TitleAsync(await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInRequest(code, GoogleProof.Create().Verifier)))).Should().Be("GOOGLE_EXPIRED");
        (await client.PostAsJsonAsync("/api/auth/google", new GoogleSignInRequest(code, proof.Verifier))).StatusCode.Should().Be(HttpStatusCode.BadRequest, "sai một lần là bỏ mã");
    }

    [Theory]
    [InlineData("https://ke-xau.vn")]
    [InlineData("80")]
    [InlineData("99999")]
    [InlineData("8080@ke-xau.vn")]
    [InlineData("")]
    public async Task ItOnlyReturnsToTheApp(string to)
    {
        using var app = App();

        (await Browser(app).GetAsync($"/api/auth/google/start?challenge={GoogleProof.Create().Challenge}&to={Uri.EscapeDataString(to)}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ItReturnsToThePortOnThisComputer_OrToTheAppLink()
    {
        using var app = App();
        var client = Browser(app);
        Be();

        (await ThroughBrowserAsync(client, GoogleProof.Create(), "51234")).ToString().Should().StartWith("http://127.0.0.1:51234/?code=");
        (await ThroughBrowserAsync(client, GoogleProof.Create(), "vinaflashdev")).ToString().Should().StartWith("vinaflashdev://google/?code=");
    }

    [Fact]
    public async Task CancelledOrStaleTurns_GetAClearAnswer()
    {
        using var app = App();
        var client = Browser(app);
        var start = await client.GetAsync($"/api/auth/google/start?challenge={GoogleProof.Create().Challenge}&to=51234");
        string state = QueryOf(start.Headers.Location!)["state"];

        (await client.GetAsync($"/api/auth/google/callback?state={state}&error=access_denied")).Headers.Location!.Query.Should().Be("?error=cancelled");
        var again = await client.GetAsync($"/api/auth/google/callback?state={state}&code=x");
        again.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await again.Content.ReadAsStringAsync()).Should().Contain("hết hạn");
    }

    public static TheoryData<string> BadCards => new() { "issuer", "audience", "expired", "nonce", "unverified", "refused" };

    [Theory]
    [MemberData(nameof(BadCards))]
    public async Task ACardThatIsNotForUs_IsRefused(string wrong)
    {
        using var app = App();
        Be();
        switch (wrong)
        {
            case "issuer": _google.Issuer = "https://ke-xau.vn"; break;
            case "audience": _google.Audience = "app-khac"; break;
            case "expired": _google.Expires = DateTime.UtcNow.AddMinutes(-5); break;
            case "nonce": _google.Claims["nonce"] = "sai"; break;
            case "unverified": _google.Claims["email_verified"] = "false"; break;
            case "refused": _google.Status = HttpStatusCode.Unauthorized; break;
        }

        (await ThroughBrowserAsync(Browser(app), GoogleProof.Create())).Query.Should().Be("?error=failed");
    }

    [Fact]
    public async Task WhenSignUpIsClosed_OnlyOldAccountsComeIn()
    {
        using var app = App();
        var client = Browser(app);
        string old = Be(subject: "nguoi-cu");
        (await SignInAsync(client)).StatusCode.Should().Be(HttpStatusCode.OK);
        var admin = Browser(app);
        admin.DefaultRequestHeaders.Authorization = (await _factory.CreateAccountAsync(admin: true)).Client.DefaultRequestHeaders.Authorization;
        Task<HttpResponseMessage> Open(bool on) => admin.PutAsJsonAsync($"/api/admin/features/{FeatureCodes.SignUp}", new { on, reason = "Thử công tắc" });
        (await Open(false)).StatusCode.Should().Be(HttpStatusCode.OK);
        try
        {
            Be();
            (await SignInAsync(client)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            Be(old, subject: "nguoi-cu");
            (await SignInAsync(client)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            await Open(true);
        }
    }
}
