using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Events;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/events")]
public sealed class AdminEventsController : ControllerBase
{
    private readonly ISeasonalEventService _eventService;
    private readonly IAuditLogService _audit;

    public AdminEventsController(ISeasonalEventService eventService, IAuditLogService audit)
    {
        _eventService = eventService;
        _audit = audit;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<SeasonalEventSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAll(CancellationToken ct)
    {
        var list = await _eventService.AdminListAllEventsAsync(ct);
        return Ok(list);
    }

    [HttpGet("templates")]
    [ProducesResponseType(typeof(IReadOnlyList<VietnameseHolidayTemplateDto>), StatusCodes.Status200OK)]
    public IActionResult GetVietnameseTemplates()
    {
        return Ok(SeasonalEventPolicy.GetVietnameseHolidayTemplates());
    }

    [HttpGet("{eventId:guid}")]
    [ProducesResponseType(typeof(AdminEventConfigDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid eventId, CancellationToken ct)
    {
        var result = await _eventService.AdminGetEventAsync(eventId, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
    }

    [HttpGet("reward-options")]
    [ProducesResponseType(typeof(IReadOnlyList<AdminRewardOptionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RewardOptions(CancellationToken ct) =>
        Ok(await _eventService.AdminListRewardOptionsAsync(ct));

    [HttpPost]
    [ProducesResponseType(typeof(SeasonalEventSummaryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] AdminUpsertSeasonalEventRequest request, CancellationToken ct)
    {
        var result = await _eventService.AdminUpsertEventAsync(null, request, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        await _audit.RecordAsync(
            User.GetUserId(), "SEASONAL_EVENT_CREATE", "SeasonalEvent",
            result.Value!.EventId.ToString(), new { result.Value.Code, result.Value.Name },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpPut("{eventId:guid}")]
    [ProducesResponseType(typeof(SeasonalEventSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(Guid eventId, [FromBody] AdminUpsertSeasonalEventRequest request, CancellationToken ct)
    {
        var result = await _eventService.AdminUpsertEventAsync(eventId, request, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        await _audit.RecordAsync(
            User.GetUserId(), "SEASONAL_EVENT_UPDATE", "SeasonalEvent",
            eventId.ToString(), new { result.Value!.Code, result.Value.Status },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(result.Value);
    }

    public sealed record EventEmergencyRequest(bool Disabled);

    [HttpPost("{eventId:guid}/emergency-toggle")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> EmergencyToggle(Guid eventId, [FromBody] EventEmergencyRequest request, CancellationToken ct)
    {
        var result = await _eventService.AdminSetEmergencyDisableAsync(eventId, request.Disabled, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        await _audit.RecordAsync(
            User.GetUserId(),
            request.Disabled ? "SEASONAL_EVENT_EMERGENCY_DISABLE" : "SEASONAL_EVENT_EMERGENCY_ENABLE",
            "SeasonalEvent",
            eventId.ToString(),
            new { request.Disabled },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            ct);

        return Ok(new { eventId, isEmergencyDisabled = result.Value });
    }
}
