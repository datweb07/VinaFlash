using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Events;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/events")]
public sealed class SeasonalEventsController : ControllerBase
{
    private readonly ISeasonalEventService _eventService;

    public SeasonalEventsController(ISeasonalEventService eventService)
    {
        _eventService = eventService;
    }

    [HttpGet("active")]
    [ProducesResponseType(typeof(ActiveEventsOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActiveEvents(CancellationToken ct)
    {
        var overview = await _eventService.GetActiveEventsAsync(User.GetUserId(), ct);
        return Ok(overview);
    }

    [HttpGet("{eventId:guid}")]
    [ProducesResponseType(typeof(SeasonalEventDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEventDetail(Guid eventId, CancellationToken ct)
    {
        var result = await _eventService.GetEventDetailAsync(User.GetUserId(), eventId, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(result.Value);
    }

    [HttpPost("{eventId:guid}/tasks/{taskId:guid}/claim")]
    [ProducesResponseType(typeof(ClaimEventRewardResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ClaimTask(Guid eventId, Guid taskId, CancellationToken ct)
    {
        var result = await _eventService.ClaimTaskAsync(User.GetUserId(), eventId, taskId, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [HttpPost("{eventId:guid}/tiers/{tierOrder:int}/claim")]
    [ProducesResponseType(typeof(ClaimEventRewardResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ClaimTier(Guid eventId, int tierOrder, CancellationToken ct)
    {
        var result = await _eventService.ClaimTierAsync(User.GetUserId(), eventId, tierOrder, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [HttpPost("{eventId:guid}/daily-gifts/{step:int}/claim")]
    [ProducesResponseType(typeof(ClaimEventRewardResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ClaimDailyGift(Guid eventId, int step, CancellationToken ct)
    {
        var result = await _eventService.ClaimDailyGiftAsync(User.GetUserId(), eventId, step, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
    }

    [HttpPost("{eventId:guid}/shop/purchase")]
    [RequiresUnrestrictedBehavior(RestrictedBehavior.Purchases)]
    [RequiresFeature(FeatureCodes.ShopEvents)]
    [ProducesResponseType(typeof(PurchaseEventShopItemResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> PurchaseEventShopItem(
        Guid eventId,
        [FromBody] PurchaseEventShopItemRequest request,
        CancellationToken ct)
    {
        var result = await _eventService.PurchaseEventShopItemAsync(User.GetUserId(), eventId, request, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }
}
