using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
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

    public sealed record SeasonRow(string WeekKey, DateTime StartsAtUtc, DateTime EndsAtUtc, bool IsFinalized, DateTime? FinalizedAtUtc, bool HasEnded, int Members);

    /// <summary>12 tuần gần nhất. Việc định kỳ tự chốt; nút chốt tay chỉ để dùng khi việc đó không chạy.</summary>
    [HttpGet("seasons")]
    [ProducesResponseType(typeof(IReadOnlyList<SeasonRow>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Seasons([FromServices] AppDbContext db, [FromServices] IDateTimeProvider clock, CancellationToken ct)
    {
        var now = clock.UtcNow;
        return Ok(await db.LeagueSeasons.AsNoTracking().OrderByDescending(s => s.StartsAtUtc).Take(12)
            .Select(s => new SeasonRow(s.WeekKey, s.StartsAtUtc, s.EndsAtUtc, s.IsFinalized, s.FinalizedAtUtc, s.EndsAtUtc <= now, s.Groups.SelectMany(g => g.Members).Count()))
            .ToListAsync(ct));
    }

    [HttpPost("settle/{weekKey}")]
    [ProducesResponseType(typeof(LeagueSettlementSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SettleWeek(string weekKey, [FromServices] AppDbContext db, [FromServices] IDateTimeProvider clock, CancellationToken ct)
    {
        var season = await db.LeagueSeasons.AsNoTracking().Where(s => s.WeekKey == weekKey).Select(s => new { s.EndsAtUtc }).FirstOrDefaultAsync(ct);
        if (season is null) return Problem(title: "SEASON_NOT_FOUND", detail: "Không tìm thấy tuần này.", statusCode: StatusCodes.Status404NotFound);
        // Chốt sớm là trao thưởng theo thứ hạng chưa xong và không mở lại được
        if (season.EndsAtUtc > clock.UtcNow) return Problem(title: "SEASON_RUNNING", detail: "Tuần này chưa kết thúc nên chưa chốt được.", statusCode: StatusCodes.Status409Conflict);

        var summary = await _leagueService.SettleWeekIdempotentAsync(weekKey, ct);

        await _audit.RecordAsync(
            User.GetUserId(), "LEAGUE_WEEK_SETTLE", "LeagueSeason",
            weekKey, summary, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(summary);
    }
}
