using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Compliance;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Route("api/privacy")]
public sealed class PrivacyController : ControllerBase
{
    private readonly IComplianceService _compliance;

    public PrivacyController(IComplianceService compliance)
    {
        _compliance = compliance;
    }

    [AllowAnonymous]
    [HttpGet("policy")]
    [ProducesResponseType(typeof(PrivacyPolicyDocumentDto), StatusCodes.Status200OK)]
    public IActionResult GetPolicy()
    {
        return Ok(_compliance.GetPolicyDocument());
    }

    [Authorize]
    [HttpGet("status")]
    [ProducesResponseType(typeof(PrivacyComplianceStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        var status = await _compliance.GetStatusAsync(User.GetUserId(), ct);
        return Ok(status);
    }

    [Authorize]
    [HttpPut("consents")]
    [ProducesResponseType(typeof(PrivacyComplianceStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateConsents([FromBody] UpdateConsentsRequest request, CancellationToken ct)
    {
        var result = await _compliance.UpdateConsentsAndAgeGateAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [Authorize]
    [HttpGet("export")]
    [ProducesResponseType(typeof(UserDataExportDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportMyData(CancellationToken ct)
    {
        var result = await _compliance.ExportMyDataAsync(User.GetUserId(), ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(result.Value);
    }

    [Authorize]
    [HttpPost("delete-request")]
    [ProducesResponseType(typeof(PrivacyComplianceStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RequestAccountDeletion([FromBody] RequestAccountDeletionRequest request, CancellationToken ct)
    {
        var result = await _compliance.RequestAccountDeletionAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    [Authorize]
    [HttpPost("delete-cancel")]
    [ProducesResponseType(typeof(PrivacyComplianceStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CancelAccountDeletion(CancellationToken ct)
    {
        var result = await _compliance.CancelAccountDeletionAsync(User.GetUserId(), ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        return Ok(result.Value);
    }

    public sealed record ValidateNameRequest(string Input, bool IsUsername);

    [Authorize]
    [HttpPost("validate-name")]
    [ProducesResponseType(typeof(DisplayNameValidationResult), StatusCodes.Status200OK)]
    public IActionResult ValidateName([FromBody] ValidateNameRequest request)
    {
        return Ok(PrivacyAndModerationPolicy.ValidateDisplayNameOrUsername(request.Input, request.IsUsername));
    }
}
