using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Social;
using VinaFlash.Infrastructure.Server.Features;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class FriendsController : ControllerBase
{
    private readonly ISocialService _socialService;
    private readonly IValidator<CreateUserReportRequest> _reportValidator;

    public FriendsController(
        ISocialService socialService,
        IValidator<CreateUserReportRequest> reportValidator)
    {
        _socialService = socialService;
        _reportValidator = reportValidator;
    }

    [HttpGet]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(IReadOnlyList<FriendSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFriends(CancellationToken ct)
    {
        var friends = await _socialService.GetFriendsAsync(User.GetUserId(), ct);
        return Ok(friends);
    }

    [HttpGet("suggestions")]
    [ProducesResponseType(typeof(IReadOnlyList<FriendSuggestionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSuggestions(CancellationToken ct) =>
        Ok(await _socialService.GetSuggestionsAsync(User.GetUserId(), ct));

    [HttpGet("requests")]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(IReadOnlyList<FriendRequestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPendingRequests(CancellationToken ct)
    {
        var requests = await _socialService.GetPendingRequestsAsync(User.GetUserId(), ct);
        return Ok(requests);
    }

    [HttpGet("search")]
    [RequiresSocialAge]
    [EnableRateLimiting("friend-search")]
    [ProducesResponseType(typeof(IReadOnlyList<UserSearchResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Search([FromQuery] string q, CancellationToken ct)
    {
        var result = await _socialService.SearchUsersAsync(User.GetUserId(), q, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [HttpPost("requests")]
    [RequiresFeature(FeatureCodes.Invites)]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(FriendRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SendRequest([FromBody] SendFriendRequestDto request, CancellationToken ct)
    {
        var result = await _socialService.SendFriendRequestAsync(User.GetUserId(), request.TargetUserId, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == VinaFlash.Infrastructure.Server.Services.UserRestrictionService.ErrorCode
                ? StatusCodes.Status403Forbidden
                : result.ErrorCode == "USER_NOT_FOUND" ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }

    [HttpPost("requests/{friendshipId:guid}/respond")]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RespondRequest(
        Guid friendshipId,
        [FromBody] RespondFriendRequestDto request,
        CancellationToken ct)
    {
        var result = await _socialService.RespondFriendRequestAsync(User.GetUserId(), friendshipId, request.Accept, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode switch
            {
                "FORBIDDEN" or VinaFlash.Infrastructure.Server.Services.UserRestrictionService.ErrorCode => StatusCodes.Status403Forbidden,
                "REQUEST_NOT_FOUND" => StatusCodes.Status404NotFound,
                _ => StatusCodes.Status400BadRequest
            };
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(new { accepted = result.Value });
    }

    [HttpDelete("{targetUserId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveOrCancel(Guid targetUserId, CancellationToken ct)
    {
        var result = await _socialService.CancelOrRemoveFriendshipAsync(User.GetUserId(), targetUserId, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        return NoContent();
    }

    [HttpPost("{targetUserId:guid}/follow")]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ToggleFollow(Guid targetUserId, CancellationToken ct)
    {
        var result = await _socialService.ToggleFollowAsync(User.GetUserId(), targetUserId, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "USER_NOT_FOUND"
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(new { isFollowing = result.Value });
    }

    [HttpPost("{targetUserId:guid}/block")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> BlockUser(Guid targetUserId, CancellationToken ct)
    {
        var result = await _socialService.BlockUserAsync(User.GetUserId(), targetUserId, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "USER_NOT_FOUND"
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return NoContent();
    }

    [HttpDelete("{targetUserId:guid}/block")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnblockUser(Guid targetUserId, CancellationToken ct)
    {
        var result = await _socialService.UnblockUserAsync(User.GetUserId(), targetUserId, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "FORBIDDEN"
                ? StatusCodes.Status403Forbidden
                : StatusCodes.Status404NotFound;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return NoContent();
    }

    [HttpPost("reports")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ReportUser([FromBody] CreateUserReportRequest request, CancellationToken ct)
    {
        var validation = await _reportValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var result = await _socialService.ReportUserAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "USER_NOT_FOUND"
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Created(string.Empty, new { reportId = result.Value });
    }

    [HttpGet("privacy")]
    [ProducesResponseType(typeof(PrivacySettingsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPrivacy(CancellationToken ct)
    {
        var settings = await _socialService.GetPrivacySettingsAsync(User.GetUserId(), ct);
        return Ok(settings);
    }

    [HttpPut("privacy")]
    [ProducesResponseType(typeof(PrivacySettingsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdatePrivacy([FromBody] PrivacySettingsDto request, CancellationToken ct)
    {
        var updated = await _socialService.UpdatePrivacySettingsAsync(User.GetUserId(), request, ct);
        return Ok(updated);
    }
}

[ApiController]
[Authorize]
[Route("api/profiles")]
public sealed class PublicProfilesController : ControllerBase
{
    private readonly ISocialService _socialService;

    public PublicProfilesController(ISocialService socialService)
    {
        _socialService = socialService;
    }

    [HttpGet("{username}")]
    [ProducesResponseType(typeof(PublicUserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByUsername(string username, CancellationToken ct)
    {
        var result = await _socialService.GetPublicProfileByUsernameAsync(User.GetUserId(), username, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(result.Value);
    }
}
