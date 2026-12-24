using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Application.DTOs;

namespace VinaFlash.Tests.Integration;

public sealed class RateLimitingIntegrationTests : IClassFixture<HardenedApiFactory>, IClassFixture<DirectApiFactory>
{
    private const int LoginLimit = 10;
    private readonly HardenedApiFactory _behindProxy;
    private readonly DirectApiFactory _direct;

    public RateLimitingIntegrationTests(HardenedApiFactory behindProxy, DirectApiFactory direct)
    {
        _behindProxy = behindProxy;
        _direct = direct;
    }

    private static HttpRequestMessage Login(string forwardedFor, string connectionIp = "10.0.0.5")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new LoginRequest("nobody@vinaflash.vn", "WrongPass123"))
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        request.Headers.Add(HardenedApiFactory.ConnectionIpHeader, connectionIp);
        return request;
    }

    private static async Task<List<HttpStatusCode>> SendAsync(HttpClient client, int count, Func<int, HttpRequestMessage> build)
    {
        var statuses = new List<HttpStatusCode>();
        for (int i = 0; i < count; i++) statuses.Add((await client.SendAsync(build(i))).StatusCode);
        return statuses;
    }

    [Fact]
    public async Task Login_IsLimitedPerRealIp_AndOtherIpsAreNotAffected()
    {
        var client = _behindProxy.CreateClient();

        // Đường đi thật: client → Cloudflare (172.68.x) → mạng nội bộ Render (10.x)
        var first = await SendAsync(client, LoginLimit, _ => Login("203.0.113.10, 172.68.1.9"));
        first.Should().NotContain(HttpStatusCode.TooManyRequests);

        var blocked = await client.SendAsync(Login("203.0.113.10, 172.68.1.9"));
        blocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        blocked.Headers.RetryAfter.Should().NotBeNull();
        var problem = await blocked.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Title.Should().Be("TOO_MANY_REQUESTS");
        problem.Detail.Should().NotBeNullOrWhiteSpace();

        (await client.SendAsync(Login("203.0.113.11, 172.68.1.9"))).StatusCode
            .Should().NotBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task SpoofedForwardedFor_CannotBypassLimit_BehindProxy()
    {
        var client = _behindProxy.CreateClient();

        // Kẻ tấn công đổi phần tự khai (bên trái) mỗi lần, kể cả giả làm IP nội bộ hay IP Cloudflare
        string[] fakes = ["1.1.1.", "10.9.9.", "172.68.5."];
        var statuses = await SendAsync(client, LoginLimit + 1, i => Login($"{fakes[i % 3]}{i + 1}, 198.51.100.77, 172.68.1.9"));

        statuses.Take(LoginLimit).Should().NotContain(HttpStatusCode.TooManyRequests);
        statuses.Last().Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task SpoofedForwardedFor_IsIgnored_WhenConnectionIsNotATrustedProxy()
    {
        // Kết nối thẳng từ một IP lạ, dù API đang bật chế độ tin proxy
        var statuses = await SendAsync(_behindProxy.CreateClient(), LoginLimit + 1, i => Login($"1.2.3.{i + 1}", "198.51.100.200"));
        statuses.Last().Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task SpoofedForwardedFor_IsIgnored_WhenNotBehindProxy()
    {
        var statuses = await SendAsync(_direct.CreateClient(), LoginLimit + 1, i => Login($"1.2.3.{i + 1}"));
        statuses.Last().Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData("/api/auth/register", 10, "198.51.100.1")]
    [InlineData("/api/auth/refresh", 30, "198.51.100.2")]
    public async Task RegisterAndRefresh_AreLimited(string path, int limit, string ip)
    {
        var client = _behindProxy.CreateClient();
        var statuses = await SendAsync(client, limit + 1, _ =>
        {
            var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(new { }) };
            request.Headers.Add("X-Forwarded-For", ip);
            return request;
        });

        statuses.Take(limit).Should().NotContain(HttpStatusCode.TooManyRequests);
        statuses.Last().Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task AuthenticatedLimits_ArePerUser_EvenOnTheSameIp()
    {
        const int friendSearchLimit = 20;
        var alice = await RegisterAsync("192.0.2.50");
        var bob = await RegisterAsync("192.0.2.50");

        var aliceStatuses = await SendAsync(alice, friendSearchLimit + 1, _ => Search("192.0.2.50"));
        aliceStatuses.Take(friendSearchLimit).Should().OnlyContain(s => s == HttpStatusCode.OK);
        aliceStatuses.Last().Should().Be(HttpStatusCode.TooManyRequests);

        // Cùng một wifi nhưng người khác thì vẫn dùng bình thường
        (await bob.SendAsync(Search("192.0.2.50"))).StatusCode.Should().Be(HttpStatusCode.OK);

        // Đổi mạng không xóa được giới hạn của người đã bị chặn
        (await alice.SendAsync(Search("192.0.2.99"))).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    private static HttpRequestMessage Search(string ip)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/friends/search?q=learner");
        request.Headers.Add("X-Forwarded-For", ip);
        return request;
    }

    private async Task<HttpClient> RegisterAsync(string ip)
    {
        var client = _behindProxy.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/register")
        {
            Content = JsonContent.Create(new RegisterRequest($"rate_{Guid.NewGuid():N}@vinaflash.vn", "StrongPass123", "Người Học"))
        };
        request.Headers.Add("X-Forwarded-For", ip);
        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }
}
