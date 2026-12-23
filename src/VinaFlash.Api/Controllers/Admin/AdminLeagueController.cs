using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.League;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/league")]
public sealed class AdminLeagueController : ControllerBase
{
    private readonly ILeagueService _leagueService;
    private readonly IAuditLogService _audit;

    public AdminLeagueController(ILeagueService leagueService, IAuditLogService audit)
    {
        _leagueService = leagueService;
        _audit = audit;
    }

    [HttpGet("anomalies")]
    [ProducesResponseType(typeof(IReadOnlyList<XpAnomalyFlagDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAnomalies([FromQuery] AnomalyFlagStatus? status, CancellationToken ct)
    {
        var list = await _leagueService.AdminGetAnomalyFlagsAsync(status, ct);
        return Ok(list);
    }

    public sealed record ReviewAnomalyRequest(bool ConfirmDisqualify);

    [HttpPost("anomalies/{flagId:guid}/review")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReviewAnomaly(Guid flagId, [FromBody] ReviewAnomalyRequest request, CancellationToken ct)
    {
        var result = await _leagueService.AdminReviewAnomalyFlagAsync(User.GetUserId(), flagId, request.ConfirmDisqualify, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        await _audit.RecordAsync(
            User.GetUserId(),
            request.ConfirmDisqualify ? "LEAGUE_ANOMALY_DISQUALIFY" : "LEAGUE_ANOMALY_DISMISS",
            "XpAnomalyFlag",
            flagId.ToString(),
            new { request.ConfirmDisqualify },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            ct);

        return Ok(new { flagId, disqualified = result.Value });
    }

    [HttpPost("settle/{weekKey}")]
    [ProducesResponseType(typeof(LeagueSettlementSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SettleWeek(string weekKey, CancellationToken ct)
    {
        var summary = await _leagueService.SettleWeekIdempotentAsync(weekKey, ct);

        await _audit.RecordAsync(
            User.GetUserId(), "LEAGUE_WEEK_SETTLE", "LeagueSeason",
            weekKey, summary, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(summary);
    }
}
