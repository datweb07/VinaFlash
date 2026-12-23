using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.League;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/league")]
public sealed class LeagueController : ControllerBase
{
    private readonly ILeagueService _leagueService;

    public LeagueController(ILeagueService leagueService)
    {
        _leagueService = leagueService;
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(LeagueOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyLeague(CancellationToken ct)
    {
        var overview = await _leagueService.GetMyLeagueOverviewAsync(User.GetUserId(), ct);
        return Ok(overview);
    }

    [HttpPost("rewards/{leagueMemberId:guid}/claim")]
    [ProducesResponseType(typeof(ClaimLeagueRewardResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ClaimReward(Guid leagueMemberId, CancellationToken ct)
    {
        var result = await _leagueService.ClaimLastSeasonRewardAsync(User.GetUserId(), leagueMemberId, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "REWARD_NOT_FOUND"
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }

    [HttpGet("/api/leaderboards")]
    [ProducesResponseType(typeof(ScopedLeaderboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetScopedLeaderboard(
        [FromQuery] LeaderboardScope scope = LeaderboardScope.Friends,
        [FromQuery] int limit = 50,
        CancellationToken ct = default)
    {
        var board = await _leagueService.GetScopedLeaderboardAsync(User.GetUserId(), scope, limit, ct);
        return Ok(board);
    }
}
