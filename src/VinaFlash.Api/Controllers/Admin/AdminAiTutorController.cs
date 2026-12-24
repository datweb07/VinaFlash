using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/ai-tutor")]
public sealed class AdminAiTutorController : ControllerBase
{
    private readonly IAiTutorService _aiTutorService;

    public AdminAiTutorController(IAiTutorService aiTutorService)
    {
        _aiTutorService = aiTutorService;
    }

    [HttpGet("cost-summary")]
    [ProducesResponseType(typeof(AiTutorAdminCostSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCostSummary(CancellationToken ct)
    {
        var summary = await _aiTutorService.GetAdminCostSummaryAsync(ct);
        return Ok(summary);
    }

    public sealed record EmergencyToggleRequest(bool EmergencyDisabled, string Reason);

    [HttpPost("emergency-kill-switch")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ToggleEmergencyKillSwitch(
        [FromBody] EmergencyToggleRequest request,
        CancellationToken ct)
    {
        var result = await _aiTutorService.SetEmergencyKillSwitchAsync(
            User.GetUserId(), request.EmergencyDisabled, request.Reason, ct);

        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(new { emergencyDisabled = result.Value });
    }
}
