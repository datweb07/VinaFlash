using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using VinaFlash.Application.Common;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Identity;

public sealed class GoogleSignInOptions
{
    public const string SectionName = "Google";

    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;

    // Chỉ đổi khi thử với máy chủ Google giả
    public string AuthorizeUrl { get; set; } = "https://accounts.google.com/o/oauth2/v2/auth";
    public string TokenUrl { get; set; } = "https://oauth2.googleapis.com/token";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}

public interface IGoogleSignInService
{
    bool IsConfigured { get; }

    /// <summary>Địa chỉ trang đăng nhập của Google, hoặc null khi yêu cầu không hợp lệ.</summary>
    string? Start(string? challenge, string? to, string redirectUri);

    /// <summary>Địa chỉ đưa người dùng về app, hoặc null khi lượt đăng nhập đã hết hạn.</summary>
    Task<string?> ReturnAsync(string? state, string? code, string redirectUri, CancellationToken ct = default);

    Task<Result<AuthResponse>> ExchangeAsync(GoogleSignInRequest request, CancellationToken ct = default);
}

/// <summary>
/// Đăng nhập bằng Google cho app. Trình duyệt chỉ mang về app một mã dùng một lần; app phải kèm chuỗi bí mật đã tạo lúc bắt đầu
/// mới đổi được mã đó thành phiên đăng nhập, nên ai chặn được đường về cũng không dùng được.
/// </summary>
public sealed class GoogleSignInService : IGoogleSignInService
{
    public const string Provider = "Google";
    public const string NeedsPassword = "GOOGLE_NEEDS_PASSWORD";
    public const string Refused = "GOOGLE_REFUSED";
    public const int MaxPasswordTries = 5;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private static readonly string[] AppSchemes = ["vinaflash", "vinaflashdev"];
    private static readonly string[] Issuers = ["https://accounts.google.com", "accounts.google.com"];

    private readonly HttpClient _http;
    private readonly GoogleSignInOptions _options;
    private readonly IMemoryCache _cache;
    private readonly UserManager<AppUser> _users;
    private readonly AppDbContext _db;
    private readonly AuthService _auth;
    private readonly IFeatureService _features;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<GoogleSignInService> _logger;

    public GoogleSignInService(HttpClient http, IOptions<GoogleSignInOptions> options, IMemoryCache cache, UserManager<AppUser> users,
        AppDbContext db, AuthService auth, IFeatureService features, IDateTimeProvider clock, ILogger<GoogleSignInService> logger)
    {
        (_http, _options, _cache, _users, _db) = (http, options.Value, cache, users, db);
        (_auth, _features, _clock, _logger) = (auth, features, clock, logger);
    }

    private sealed record Pending(string Challenge, string Back, string Nonce);

    private sealed record Person(string Subject, string Email, string Name);

    private sealed class Ticket(string challenge, Person person)
    {
        public string Challenge => challenge;
        public Person Person => person;
        public SemaphoreSlim Turn { get; } = new(1, 1);
        public int Tries;
        public bool Used;
    }

    public bool IsConfigured => _options.IsConfigured;

    public string? Start(string? challenge, string? to, string redirectUri)
    {
        if (!IsConfigured || !IsHash(challenge) || BackAddress(to) is not { } back) return null;
        string state = Secret(), nonce = Secret();
        _cache.Set(StateKey(state), new Pending(challenge!, back, nonce), Lifetime);
        return QueryHelpers.AddQueryString(_options.AuthorizeUrl, new Dictionary<string, string?>
        {
            ["client_id"] = _options.ClientId.Trim(),
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = "openid email profile",
            ["state"] = state,
            ["nonce"] = nonce,
            // Máy dùng chung: luôn cho chọn tài khoản thay vì vào thẳng tài khoản của người trước
            ["prompt"] = "select_account"
        });
    }

    public async Task<string?> ReturnAsync(string? state, string? code, string redirectUri, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(state) || state.Length > 100 || !_cache.TryGetValue(StateKey(state), out Pending? pending) || pending is null) return null;
        _cache.Remove(StateKey(state));
        if (string.IsNullOrEmpty(code)) return QueryHelpers.AddQueryString(pending.Back, "error", "cancelled");
        if (await AskGoogleAsync(code, redirectUri, pending.Nonce, ct) is not { } person) return QueryHelpers.AddQueryString(pending.Back, "error", "failed");

        string ticket = Secret();
        _cache.Set(TicketKey(ticket), new Ticket(pending.Challenge, person), Lifetime);
        return QueryHelpers.AddQueryString(pending.Back, "code", ticket);
    }

    public async Task<Result<AuthResponse>> ExchangeAsync(GoogleSignInRequest request, CancellationToken ct = default)
    {
        var expired = Fail("GOOGLE_EXPIRED", "Lượt đăng nhập Google đã hết hạn. Bạn bấm lại nút Google nhé.");
        if (request.Code is not { Length: > 0 and <= 100 } || !_cache.TryGetValue(TicketKey(request.Code), out Ticket? ticket) || ticket is null) return expired;

        await ticket.Turn.WaitAsync(ct);
        try
        {
            if (ticket.Used) return expired;
            if (!Matches(request.Verifier, ticket.Challenge))
            {
                Burn(request.Code, ticket);
                return expired;
            }

            var result = await SignInAsync(ticket, request.Password, ct);
            if (result.IsSuccess || result.ErrorCode != NeedsPassword) Burn(request.Code, ticket);
            return result;
        }
        finally
        {
            ticket.Turn.Release();
        }
    }

    private async Task<Result<AuthResponse>> SignInAsync(Ticket ticket, string? password, CancellationToken ct)
    {
        var person = ticket.Person;
        var user = await _users.FindByLoginAsync(Provider, person.Subject);
        bool isNew = false;
        if (user is null)
        {
            user = await _users.FindByEmailAsync(person.Email);
            if (user is not null)
            {
                if (await RefusalAsync(user) is { } no) return no;
                // Lúc đăng ký bằng mật khẩu, email chưa từng được xác minh: người khác có thể đã đăng ký trước bằng email này.
                // Tự nối là để họ giữ chung tài khoản, nên phải nhập đúng mật khẩu một lần.
                if (string.IsNullOrEmpty(password)) return Fail(NeedsPassword, "Email này đã có tài khoản VinaFlash. Nhập mật khẩu một lần để nối với Google.");
                if (!await _users.CheckPasswordAsync(user, password))
                {
                    return ++ticket.Tries >= MaxPasswordTries
                        ? Fail("GOOGLE_EXPIRED", "Sai mật khẩu nhiều lần. Bạn bấm lại nút Google nhé.")
                        : Fail(NeedsPassword, "Mật khẩu chưa đúng. Quên thì đặt lại rồi thử lại nhé.");
                }

                user.EmailConfirmed = true;
                if (!(await _users.AddLoginAsync(user, Login(person))).Succeeded) return Trouble();
            }
            else
            {
                if (!await _features.IsOnAsync(FeatureCodes.SignUp, null, ct)) return Fail(Refused, FeatureService.OffMessage(FeatureCodes.SignUp));
                user = await CreateAsync(person, ct);
                if (user is null) return Trouble();
                isNew = true;
            }
        }
        else if (await RefusalAsync(user) is { } no)
        {
            return no;
        }

        user.LastActiveAt = _clock.UtcNow;
        return Result<AuthResponse>.Success(await _auth.IssueTokensAsync(user, ct) with { IsNew = isNew });
    }

    private async Task<Result<AuthResponse>?> RefusalAsync(AppUser user)
    {
        if (user.IsLockedNow()) return Fail(Refused, "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ quản trị viên.");
        // Tài khoản quản trị chỉ vào bằng mật khẩu, để lộ tài khoản Google không kéo theo lộ quyền quản trị
        return await _users.IsInRoleAsync(user, AppRoles.Admin) ? Fail(Refused, "Tài khoản quản trị chỉ đăng nhập bằng email và mật khẩu.") : null;
    }

    private Task<AppUser?> CreateAsync(Person person, CancellationToken ct) =>
        _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var user = new AppUser
            {
                Id = Guid.NewGuid(),
                UserName = person.Email,
                Email = person.Email,
                EmailConfirmed = true,
                DisplayName = person.Name,
                CreatedAt = _clock.UtcNow
            };
            // Hai lượt đăng nhập đầu tiên cùng lúc: lượt sau vướng email trùng và người học chỉ cần bấm lại
            if (!(await _users.CreateAsync(user)).Succeeded || !(await _users.AddToRoleAsync(user, AppRoles.User)).Succeeded
                || !(await _users.AddLoginAsync(user, Login(person))).Succeeded) return null;
            await tx.CommitAsync(ct);
            return user;
        });

    private async Task<Person?> AskGoogleAsync(string code, string redirectUri, string nonce, CancellationToken ct)
    {
        try
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["code"] = code,
                ["client_id"] = _options.ClientId.Trim(),
                ["client_secret"] = _options.ClientSecret.Trim(),
                ["redirect_uri"] = redirectUri,
                ["grant_type"] = "authorization_code"
            });
            using var response = await _http.PostAsync(_options.TokenUrl, form, ct);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (!response.IsSuccessStatusCode)
            {
                // Tên lỗi của Google ("invalid_client", "redirect_uri_mismatch") không chứa bí mật và nói đúng chỗ cấu hình sai
                _logger.LogWarning("Google từ chối đăng nhập: {Error}", body.TryGetProperty("error", out var error) ? error.ToString() : response.StatusCode.ToString());
                return null;
            }

            // Nhận thẳng từ Google qua HTTPS nên không cần kiểm chữ ký, chỉ kiểm đúng là cấp cho app này và cho lượt này
            var token = new JwtSecurityTokenHandler().ReadJwtToken(body.GetProperty("id_token").GetString());
            string? Claim(string type) => token.Claims.FirstOrDefault(c => c.Type == type)?.Value;
            string? email = Claim("email")?.Trim().ToLowerInvariant();
            if (!Issuers.Contains(token.Issuer) || !token.Audiences.Contains(_options.ClientId.Trim()) || token.ValidTo < DateTime.UtcNow || Claim("nonce") != nonce
                || string.IsNullOrEmpty(token.Subject) || string.IsNullOrEmpty(email) || !string.Equals(Claim("email_verified"), "true", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Thẻ Google không hợp lệ hoặc email chưa xác minh.");
                return null;
            }

            return new Person(token.Subject, email, CleanName(Claim("name")));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException or SecurityTokenException
            || ex is TaskCanceledException && !ct.IsCancellationRequested)
        {
            _logger.LogWarning("Không hỏi được Google: {Reason}", ex.GetType().Name);
            return null;
        }
    }

    /// <summary>Tên trên Google cũng phải qua bộ lọc tên của app. Không hợp thì dùng tên chung, người học đổi sau.</summary>
    private static string CleanName(string? name)
    {
        string text = (name ?? string.Empty).Trim();
        if (text.Length > 40) text = text[..40].Trim();
        return PrivacyAndModerationPolicy.ValidateDisplayNameOrUsername(text, isUsername: false).IsAllowed ? text : "Người học";
    }

    /// <summary>Chỉ được về đúng app trên máy của người bấm: liên kết riêng của app, hoặc một cổng trên chính máy tính đó.</summary>
    private static string? BackAddress(string? to) =>
        AppSchemes.Contains(to) ? $"{to}://google"
        : int.TryParse(to, System.Globalization.NumberStyles.None, null, out int port) && port is >= 1024 and <= 65535 ? $"http://127.0.0.1:{port}/" : null;

    private static bool IsHash(string? text) => text is { Length: 43 } && text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static bool Matches(string? verifier, string challenge) =>
        verifier is { Length: >= 43 and <= 128 }
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(GoogleProof.ChallengeOf(verifier)), Encoding.ASCII.GetBytes(challenge));

    private void Burn(string code, Ticket ticket)
    {
        ticket.Used = true;
        _cache.Remove(TicketKey(code));
    }

    private static UserLoginInfo Login(Person person) => new(Provider, person.Subject, Provider);
    private static string Secret() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
    private static string StateKey(string state) => $"google-state:{state}";
    private static string TicketKey(string code) => $"google-ticket:{code}";
    private static Result<AuthResponse> Fail(string code, string message) => Result<AuthResponse>.Failure(code, message);
    private static Result<AuthResponse> Trouble() => Fail("GOOGLE_FAILED", "Chưa đăng nhập được bằng Google. Bạn thử lại nhé.");
}
