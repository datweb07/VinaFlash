using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Practice;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class PracticeController : ControllerBase
{
    private readonly IPracticeService _practiceService;
    private readonly IValidator<SubmitPracticeResultRequest> _submitValidator;

    public PracticeController(
        IPracticeService practiceService,
        IValidator<SubmitPracticeResultRequest> submitValidator)
    {
        _practiceService = practiceService;
        _submitValidator = submitValidator;
    }

    [HttpGet("overview")]
    [ProducesResponseType(typeof(PracticeOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview(CancellationToken ct)
    {
        var overview = await _practiceService.GetOverviewAsync(User.GetUserId(), ct);
        return Ok(overview);
    }

    [HttpPost("session")]
    [ProducesResponseType(typeof(PracticeSessionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> BuildSession([FromBody] PracticeSessionRequest request, CancellationToken ct)
    {
        var session = await _practiceService.BuildSessionAsync(User.GetUserId(), request, ct);
        return Ok(session);
    }

    [HttpGet("mistakes")]
    [ProducesResponseType(typeof(IReadOnlyList<MistakeItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMistakes([FromQuery] int limit = 50, CancellationToken ct = default)
    {
        var mistakes = await _practiceService.GetUnresolvedMistakesAsync(User.GetUserId(), limit, ct);
        return Ok(mistakes);
    }

    [HttpPost("submit")]
    [EnableRateLimiting("attempt-submit")]
    [ProducesResponseType(typeof(SubmitPracticeResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Submit([FromBody] SubmitPracticeResultRequest request, CancellationToken ct)
    {
        var validation = await _submitValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var result = await _practiceService.SubmitSessionResultAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "SESSION_ID_CONFLICT"
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }
}
