using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Personalization;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/personalization")]
public sealed class PersonalizationController : ControllerBase
{
    private readonly IPersonalizationService _personalizationService;

    public PersonalizationController(IPersonalizationService personalizationService)
    {
        _personalizationService = personalizationService;
    }

    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(PersonalizedDashboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard(CancellationToken ct)
    {
        var dashboard = await _personalizationService.GetDashboardAsync(User.GetUserId(), ct);
        return Ok(dashboard);
    }

    [HttpPut("goal")]
    [ProducesResponseType(typeof(UserLearningGoalDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateGoal([FromBody] UpdateLearningGoalRequest request, CancellationToken ct)
    {
        var updated = await _personalizationService.UpdateGoalAsync(User.GetUserId(), request, ct);
        return Ok(updated);
    }

    [HttpGet("placement-bank")]
    [ProducesResponseType(typeof(IReadOnlyList<AdaptivePlacementQuestionDto>), StatusCodes.Status200OK)]
    public IActionResult GetAdaptivePlacementBank()
    {
        return Ok(_personalizationService.GetAdaptiveQuestionBank());
    }

    [HttpPost("placement-submit")]
    [ProducesResponseType(typeof(AdaptivePlacementResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SubmitAdaptivePlacement(
        [FromBody] SubmitAdaptivePlacementRequest request,
        CancellationToken ct)
    {
        var result = await _personalizationService.SubmitAdaptivePlacementAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }
}
