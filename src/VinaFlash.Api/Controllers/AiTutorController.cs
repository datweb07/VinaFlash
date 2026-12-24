using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.AiTutor;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ai-tutor")]
public sealed class AiTutorController : ControllerBase
{
    private readonly IAiTutorService _aiTutorService;

    public AiTutorController(IAiTutorService aiTutorService)
    {
        _aiTutorService = aiTutorService;
    }

    [HttpGet("status")]
    [ProducesResponseType(typeof(AiTutorQuotaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        var quota = await _aiTutorService.GetQuotaAsync(User.GetUserId(), ct);
        return Ok(quota);
    }

    [HttpGet("scenarios")]
    [ProducesResponseType(typeof(IReadOnlyList<AiTutorScenarioDto>), StatusCodes.Status200OK)]
    public IActionResult GetScenarios()
    {
        return Ok(_aiTutorService.GetScenarios());
    }

    [HttpPost("sessions")]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(AiTutorSessionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> StartSession([FromBody] StartAiTutorSessionRequest request, CancellationToken ct)
    {
        var result = await _aiTutorService.StartSessionAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "AI_TUTOR_DISABLED"
                ? StatusCodes.Status503ServiceUnavailable
                : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpGet("sessions/{sessionId:guid}")]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(AiTutorSessionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSession(Guid sessionId, CancellationToken ct)
    {
        var result = await _aiTutorService.GetSessionAsync(User.GetUserId(), sessionId, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(result.Value);
    }

    [HttpPost("sessions/{sessionId:guid}/messages")]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(AiTutorTurnResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SendMessage(
        Guid sessionId,
        [FromBody] SendAiTutorMessageRequest request,
        CancellationToken ct)
    {
        var result = await _aiTutorService.SendMessageAsync(User.GetUserId(), sessionId, request, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode switch
            {
                "AI_TUTOR_DISABLED" or "AI_NETWORK_ERROR" or "AI_TIMEOUT" or "AI_PROVIDER_ERROR" or "AI_GLOBAL_BUDGET_CAP"
                    => StatusCodes.Status503ServiceUnavailable,
                "AI_DAILY_QUOTA_EXCEEDED" => StatusCodes.Status429TooManyRequests,
                "SESSION_NOT_FOUND" => StatusCodes.Status404NotFound,
                _ => StatusCodes.Status400BadRequest
            };
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }

    [HttpPost("sessions/{sessionId:guid}/practice-drill")]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(AiTutorPracticeDrillDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GeneratePracticeDrill(Guid sessionId, CancellationToken ct)
    {
        var result = await _aiTutorService.GeneratePracticeFromSessionAsync(User.GetUserId(), sessionId, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(result.Value);
    }
}
