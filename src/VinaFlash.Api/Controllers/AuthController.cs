using VinaFlash.Api.Extensions;
using VinaFlash.Api.Startup;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaFlash.Infrastructure.Server.Services;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Identity;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<RefreshTokenRequest> _refreshValidator;

    public AuthController(
        IAuthService authService,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator,
        IValidator<RefreshTokenRequest> refreshValidator)
    {
        _authService = authService;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _refreshValidator = refreshValidator;
    }

    [HttpPost("register")]
    [RequiresFeature(FeatureCodes.SignUp)]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthRegister)]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var validation = await _registerValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var result = await _authService.RegisterAsync(request, ct);
        if (!result.IsSuccess)
        {
            var statusCode = result.ErrorCode == "EMAIL_EXISTS"
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest;

            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: statusCode);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthLogin)]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, [FromServices] IHumanCheck human, CancellationToken ct)
    {
        // Trang web gửi kèm mã chống bot, trình duyệt luôn gửi Origin. App gốc không có cả hai nên dựa vào giới hạn tần suất.
        bool fromWeb = Request.Headers.ContainsKey(HumanCheckHeader.Name) || Request.Headers.ContainsKey("Origin");
        if (fromWeb && human.IsConfigured && !await human.PassesAsync(Request.Headers[HumanCheckHeader.Name], ct)) return HumanCheckHeader.Rejected(this);

        var validation = await _loginValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var result = await _authService.LoginAsync(request, ct);
        if (!result.IsSuccess)
        {
            return Problem(
                title: result.ErrorCode,
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status401Unauthorized);
        }

        return Ok(result.Value);
    }

    /// <summary>App mở địa chỉ này trong trình duyệt. <paramref name="to"/> là liên kết riêng của app, hoặc cổng đang chờ trên máy tính.</summary>
    [HttpGet("google/start")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthGoogle)]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public IActionResult GoogleStart([FromQuery] string? challenge, [FromQuery] string? to, [FromServices] IGoogleSignInService google) =>
        google.Start(challenge, to, GoogleRedirectUri) is { } url ? GoTo(url) : BrowserPage("Chưa mở được đăng nhập Google");

    /// <summary>Google đưa người dùng về đây. Địa chỉ này phải khai trong Google Cloud.</summary>
    [HttpGet("google/callback")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthGoogle)]
    [ProducesResponseType(StatusCodes.Status302Found)]
    public async Task<IActionResult> GoogleCallback([FromQuery] string? state, [FromQuery] string? code, [FromServices] IGoogleSignInService google, CancellationToken ct) =>
        await google.ReturnAsync(state, code, GoogleRedirectUri, ct) is { } url ? GoTo(url) : BrowserPage("Lượt đăng nhập đã hết hạn");

    [HttpPost("google")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthLogin)]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Google([FromBody] GoogleSignInRequest request, [FromServices] IGoogleSignInService google, CancellationToken ct)
    {
        var result = await google.ExchangeAsync(request, ct);
        if (result.IsSuccess) return Ok(result.Value);
        // 409: email đã có tài khoản, app hỏi mật khẩu rồi gửi lại cùng mã
        return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: result.ErrorCode switch
        {
            GoogleSignInService.NeedsPassword => StatusCodes.Status409Conflict,
            GoogleSignInService.Refused => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest
        });
    }

    private string GoogleRedirectUri => $"{Request.Scheme}://{Request.Host}{Request.PathBase}/api/auth/google/callback";

    private RedirectResult GoTo(string url)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return Redirect(url);
    }

    private ContentResult BrowserPage(string title) => new()
    {
        StatusCode = StatusCodes.Status400BadRequest,
        ContentType = "text/html; charset=utf-8",
        Content = VinaFlash.Application.Common.BrowserPage.Html(title, "Bạn quay lại VinaFlash và bấm lại nút Google nhé.")
    };

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthRefresh)]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        var validation = await _refreshValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var result = await _authService.RefreshAsync(request, ct);
        if (!result.IsSuccess)
        {
            return Problem(
                title: result.ErrorCode,
                detail: result.ErrorMessage,
                statusCode: StatusCodes.Status401Unauthorized);
        }

        return Ok(result.Value);
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            await _authService.RevokeAsync(request.RefreshToken, ct);
        }

        return NoContent();
    }

    [HttpGet("features")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthFeaturesDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Features(
        [FromServices] IPasswordService passwords, [FromServices] IConfiguration configuration,
        [FromServices] VinaFlash.Application.Energy.IEnergyService energy,
        [FromServices] VinaFlash.Infrastructure.Server.Features.IFeatureService features, [FromServices] IGoogleSignInService google, CancellationToken ct)
    {
        var switches = new Dictionary<string, bool>();
        foreach (string code in VinaFlash.Application.Learner.LearnerFeatures.All) switches[code] = await features.IsOnAsync(code, null, ct);
        var web = configuration["Web:PublicUrl"]?.Trim().TrimEnd('/');
        return Ok(new AuthFeaturesDto(passwords.ResetAvailable, string.IsNullOrEmpty(web) ? null : web, await energy.GetRulesAsync(ct), switches, google.IsConfigured));
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthPassword)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request,
        [FromServices] IPasswordService passwords, CancellationToken ct)
    {
        var result = await passwords.RequestResetAsync(request, ct);
        return result.IsSuccess
            ? NoContent()
            : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthPassword)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request,
        [FromServices] IPasswordService passwords, CancellationToken ct)
    {
        var result = await passwords.ResetAsync(request, ct);
        return result.IsSuccess
            ? NoContent()
            : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
    }

    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting(RateLimitingSetup.AuthPassword)]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request,
        [FromServices] IPasswordService passwords, CancellationToken ct)
    {
        var result = await passwords.ChangeAsync(User.GetUserId(), request, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
    }

    [HttpPost("logout-all")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> LogoutAll([FromServices] IPasswordService passwords, CancellationToken ct)
    {
        await passwords.SignOutEverywhereAsync(User.GetUserId(), ct);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var result = await _authService.GetProfileAsync(userId, ct);
        if (!result.IsSuccess)
        {
            return NotFound();
        }

        return Ok(result.Value);
    }

    [HttpGet("admin-ping")]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult AdminPing()
    {
        return Ok(new { message = "Admin role verified." });
    }
}
