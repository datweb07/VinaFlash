using FluentAssertions;
using System.Net;
using System.Net.Http.Json;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Local.Services;

namespace VinaFlash.Tests.Integration;

/// <summary>Làm mới đăng nhập sau 15 phút: mã làm mới gửi hai lần thì máy chủ đăng xuất mọi máy của người học.</summary>
public sealed class SessionRenewalTests
{
    private static readonly DateTime Now = new(2026, 12, 28, 7, 0, 0, DateTimeKind.Utc);

    private sealed class Clock : IDateTimeProvider { public DateTime UtcNow => Now; }

    private sealed class Tokens : ITokenStorageService
    {
        public AuthResponse? Session = Issue(0, Now.AddMinutes(-1));
        // Kho khóa của điện thoại trả lời chậm, nên các yêu cầu song song đọc cùng một mã
        private async Task<T> Slow<T>(Func<T> read) { await Task.Delay(5); return read(); }
        public async Task SaveSessionAsync(AuthResponse auth) { await Task.Delay(5); Session = auth; }
        public Task<string?> GetAccessTokenAsync() => Slow(() => Session?.AccessToken);
        public Task<string?> GetRefreshTokenAsync() => Slow(() => Session?.RefreshToken);
        public Task<DateTime?> GetAccessTokenExpiresAtAsync() => Slow(() => Session?.AccessTokenExpiresAt);
        public Task<UserProfileDto?> GetCachedUserAsync() => Slow(() => Session?.User);
        public Task ClearSessionAsync() { Session = null; return Task.CompletedTask; }
        public DateTime? GetLastSyncedAtUtc() => null;
        public void SetLastSyncedAtUtc(DateTime? utcTimestamp) { }
        public string GetApiBaseUrl() => "http://may-chu.test";
        public void SetApiBaseUrl(string baseUrl) { }
    }

    /// <summary>Máy chủ xoay mã như thật: mã cũ gửi lại lần nữa thì hủy hết phiên.</summary>
    private sealed class Server : HttpMessageHandler
    {
        public int Renewals, Round;
        public bool Revoked;
        public HttpStatusCode? Broken;
        public Func<Task> BeforeAnswer = () => Task.Delay(20);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith("/refresh", StringComparison.Ordinal))
            {
                string? key = request.Headers.Authorization?.Parameter;
                return new(key == "khac" || (!Revoked && Round > 0 && key == $"vao-{Round}") ? HttpStatusCode.NoContent : HttpStatusCode.Unauthorized);
            }

            Interlocked.Increment(ref Renewals);
            string sent = (await request.Content!.ReadFromJsonAsync<RefreshTokenRequest>(ct))!.RefreshToken;
            await BeforeAnswer();
            if (Broken is { } status) return new(status);
            lock (this)
            {
                if (Revoked || sent != $"moi-{Round}") { Revoked = true; return new(HttpStatusCode.Unauthorized); }
                Round++;
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(Issue(Round, Now.AddMinutes(15))) };
            }
        }
    }

    private static AuthResponse Issue(int round, DateTime expires) =>
        new($"vao-{round}", expires, $"moi-{round}", Now.AddDays(14), new UserProfileDto(Guid.Empty, "a@vf.test", "A", []));

    private readonly Tokens _tokens = new();
    private readonly Server _server = new();
    private VinaFlashApiClient Client => _client ??= new(new HttpClient(_server), _tokens, new Clock());
    private VinaFlashApiClient? _client;

    [Fact]
    public async Task ManyCallsAtOnce_RenewOnlyOnce_AndStaySignedIn()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Client.MarkNotificationsReadAsync()));

        results.Should().OnlyContain(r => r.IsSuccess);
        _server.Renewals.Should().Be(1);
        _tokens.Session!.RefreshToken.Should().Be("moi-1");
    }

    [Fact]
    public async Task LeavingAPageWhileRenewing_StillKeepsTheNewSession()
    {
        using var leave = new CancellationTokenSource();
        _server.BeforeAnswer = async () => { leave.Cancel(); await Task.Delay(30); };

        await Client.MarkNotificationsReadAsync(leave.Token);
        _server.BeforeAnswer = () => Task.CompletedTask;

        (await Client.MarkNotificationsReadAsync()).IsSuccess.Should().BeTrue();
        _server.Renewals.Should().Be(1);
    }

    [Fact]
    public async Task BusyServer_DoesNotSignOut()
    {
        _server.Broken = HttpStatusCode.ServiceUnavailable;

        (await Client.MarkNotificationsReadAsync()).ErrorCode.Should().Be("NETWORK_ERROR");
        _tokens.Session.Should().NotBeNull();

        _server.Broken = null;
        (await Client.MarkNotificationsReadAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task RefusedByServer_SignsOut()
    {
        _server.Revoked = true;

        (await Client.MarkNotificationsReadAsync()).IsSuccess.Should().BeFalse();
        _tokens.Session.Should().BeNull();
    }

    [Fact]
    public async Task SigningInAsSomeoneElseWhileRenewing_KeepsTheNewAccount()
    {
        var other = new AuthResponse("khac", Now.AddMinutes(15), "khac-moi", Now.AddDays(14), new UserProfileDto(Guid.NewGuid(), "b@vf.test", "B", []));
        _server.BeforeAnswer = () => { _tokens.Session = other; return Task.CompletedTask; };

        (await Client.MarkNotificationsReadAsync()).IsSuccess.Should().BeTrue();

        _tokens.Session.Should().Be(other);
    }
}
