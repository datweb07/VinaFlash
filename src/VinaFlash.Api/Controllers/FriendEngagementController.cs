using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Social;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers;

[ApiController]
[RequiresSocialAge]
[Authorize]
[Route("api/friends")]
public sealed class FriendEngagementController : ControllerBase
{
    private readonly IFriendEngagementService _engagementService;

    public FriendEngagementController(IFriendEngagementService engagementService)
    {
        _engagementService = engagementService;
    }

    // --- GIFTS ---

    [HttpGet("gifts/catalog")]
    [ProducesResponseType(typeof(IReadOnlyList<GiftCatalogItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGiftCatalog(CancellationToken ct)
    {
        var items = await _engagementService.GetGiftCatalogAsync(User.GetUserId(), ct);
        return Ok(items);
    }

    [HttpGet("gifts/inbox")]
    [ProducesResponseType(typeof(IReadOnlyList<GiftInboxItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGiftInbox(CancellationToken ct)
    {
        var inbox = await _engagementService.GetGiftInboxAsync(User.GetUserId(), ct);
        return Ok(inbox);
    }

    [HttpPost("gifts/send")]
    [RequiresUnrestrictedBehavior(RestrictedBehavior.GiftSending)]
    [RequiresFeature(FeatureCodes.Gifts)]
    [ProducesResponseType(typeof(GiftInboxItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendGift([FromBody] SendGiftRequest request, CancellationToken ct)
    {
        var result = await _engagementService.SendGiftAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [HttpPost("gifts/{giftId:guid}/open")]
    [ProducesResponseType(typeof(OpenGiftResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> OpenGift(Guid giftId, CancellationToken ct)
    {
        var result = await _engagementService.OpenGiftAsync(User.GetUserId(), giftId, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "GIFT_NOT_FOUND"
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }

    // --- FRIEND STREAKS ---

    [HttpGet("streaks")]
    [ProducesResponseType(typeof(IReadOnlyList<FriendStreakDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFriendStreaks(CancellationToken ct)
    {
        var streaks = await _engagementService.GetFriendStreaksAsync(User.GetUserId(), ct);
        return Ok(streaks);
    }

    [HttpPost("streaks/{friendUserId:guid}/nudge")]
    [RequiresUnrestrictedBehavior(RestrictedBehavior.Nudges)]
    [RequiresFeature(FeatureCodes.Nudges)]
    [ProducesResponseType(typeof(NudgeFriendResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> NudgeFriend(Guid friendUserId, CancellationToken ct)
    {
        var result = await _engagementService.NudgeFriendAsync(User.GetUserId(), friendUserId, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    // --- FRIENDS QUESTS ---

    [HttpGet("quests")]
    [ProducesResponseType(typeof(IReadOnlyList<FriendsQuestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFriendsQuests(CancellationToken ct)
    {
        var quests = await _engagementService.GetActiveFriendsQuestsAsync(User.GetUserId(), ct);
        return Ok(quests);
    }

    [HttpPost("quests/{friendUserId:guid}/start")]
    [ProducesResponseType(typeof(FriendsQuestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> StartWeeklyQuest(Guid friendUserId, CancellationToken ct)
    {
        var result = await _engagementService.StartOrGetWeeklyQuestAsync(User.GetUserId(), friendUserId, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [HttpPost("quests/{questId:guid}/claim")]
    [ProducesResponseType(typeof(ClaimFriendsQuestResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ClaimFriendsQuest(Guid questId, CancellationToken ct)
    {
        var result = await _engagementService.ClaimFriendsQuestAsync(User.GetUserId(), questId, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode switch
            {
                "FORBIDDEN" => StatusCodes.Status403Forbidden,
                "QUEST_NOT_FOUND" => StatusCodes.Status404NotFound,
                _ => StatusCodes.Status400BadRequest
            };
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }
}
