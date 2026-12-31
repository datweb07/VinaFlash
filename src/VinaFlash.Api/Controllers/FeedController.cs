using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Feed;
using VinaFlash.Infrastructure.Server.Features;

namespace VinaFlash.Api.Controllers;

[ApiController]
[RequiresSocialAge]
[Authorize]
[Route("api/[controller]")]
public sealed class FeedController : ControllerBase
{
    private readonly IFeedService _feedService;

    public FeedController(IFeedService feedService)
    {
        _feedService = feedService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(FeedPageDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFeed(
        [FromQuery] string? cursor,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var page = await _feedService.GetFeedAsync(User.GetUserId(), cursor, pageSize, ct);
        return Ok(page);
    }

    [HttpPost("{eventId:guid}/reactions")]
    [RequiresFeature(FeatureCodes.Reactions)]
    [ProducesResponseType(typeof(ToggleReactionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ToggleReaction(
        Guid eventId,
        [FromBody] ToggleReactionRequest request,
        CancellationToken ct = default)
    {
        var result = await _feedService.ToggleReactionAsync(User.GetUserId(), eventId, request.Reaction, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: result.ErrorCode == VinaFlash.Infrastructure.Server.Services.UserRestrictionService.ErrorCode
                ? StatusCodes.Status403Forbidden : StatusCodes.Status404NotFound);
        }

        return Ok(result.Value);
    }
}
