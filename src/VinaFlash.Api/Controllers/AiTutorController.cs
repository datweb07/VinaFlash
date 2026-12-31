using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.AiTutor;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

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
    [RequiresUnrestrictedBehavior(RestrictedBehavior.Ai)]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(AiTutorSessionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> StartSession([FromBody] StartAiTutorSessionRequest request, CancellationToken ct)
    {
        var result = await _aiTutorService.StartSessionAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            int status = StatusOf(result.ErrorCode);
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
    [RequiresUnrestrictedBehavior(RestrictedBehavior.Ai)]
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
            int status = StatusOf(result.ErrorCode);
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }

    private static readonly JsonSerializerOptions EventJson = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <summary>
    /// Như trên nhưng trả lời từng phần ngay khi có (text/event-stream): nét mặt, từng câu, nghĩa, góp ý, gợi ý, từ mới, rồi kết thúc.
    /// Lỗi trước mẩu đầu tiên vẫn là ProblemDetails với mã trạng thái như endpoint cũ.
    /// </summary>
    [HttpPost("sessions/{sessionId:guid}/messages/stream")]
    [RequiresUnrestrictedBehavior(RestrictedBehavior.Ai)]
    [Produces("text/event-stream", "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> StreamMessage(Guid sessionId, [FromBody] SendAiTutorMessageRequest request)
    {
        var ct = HttpContext.RequestAborted;
        try
        {
            var result = await _aiTutorService.StreamMessageAsync(User.GetUserId(), sessionId, request, SendAsync, ct);
            return result.IsSuccess || Response.HasStarted
                ? new EmptyResult()
                : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusOf(result.ErrorCode));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Người học đã rời đi
            return new EmptyResult();
        }

        async Task SendAsync(AiTutorStreamEvent e)
        {
            if (!Response.HasStarted)
            {
                Response.ContentType = "text/event-stream; charset=utf-8";
                // Proxy ở giữa mà gom hay nén thì người học phải đợi cả câu
                Response.Headers.CacheControl = "no-cache, no-transform";
                Response.Headers["X-Accel-Buffering"] = "no";
                HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            }
            await Response.WriteAsync($"event: {e.Type}\ndata: {JsonSerializer.Serialize(e, EventJson)}\n\n", ct);
            await Response.Body.FlushAsync(ct);
        }
    }

    /// <summary>Những điều Bông nhớ về mình.</summary>
    [HttpGet("memory")]
    [ProducesResponseType(typeof(AiMemoryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMemory(CancellationToken ct) => Ok(await _aiTutorService.GetMemoryAsync(User.GetUserId(), ct));

    [HttpPut("memory")]
    [ProducesResponseType(typeof(AiMemoryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SetMemory([FromBody] AiMemorySwitchRequest request, CancellationToken ct)
    {
        await _aiTutorService.SetMemoryAsync(User.GetUserId(), request.IsOn, ct);
        return Ok(await _aiTutorService.GetMemoryAsync(User.GetUserId(), ct));
    }

    [HttpDelete("memory")]
    [HttpDelete("memory/{memoryId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Forget(Guid? memoryId, CancellationToken ct)
    {
        await _aiTutorService.ForgetAsync(User.GetUserId(), memoryId, ct);
        return NoContent();
    }

    /// <summary>Báo một câu AI viết là không ổn. Không đòi tuổi hay đồng ý dùng AI: ai đã thấy câu đó đều báo được.</summary>
    [HttpPost("reports")]
    [ProducesResponseType(typeof(AiReportReceiptDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Report([FromBody] CreateAiReportRequest request, [FromServices] AiReportService reports, CancellationToken ct)
    {
        var result = await reports.CreateAsync(User.GetUserId(), request, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusOf(result.ErrorCode));
    }

    private static int StatusOf(string? code) => code switch
    {
        "REPORT_LIMIT" => StatusCodes.Status429TooManyRequests,
        "REPORT_SUBJECT_NOT_FOUND" => StatusCodes.Status404NotFound,
        "AI_TUTOR_DISABLED" or "AI_NETWORK_ERROR" or "AI_TIMEOUT" or "AI_PROVIDER_ERROR" or "AI_GLOBAL_BUDGET_CAP" => StatusCodes.Status503ServiceUnavailable,
        "AI_DAILY_QUOTA_EXCEEDED" => StatusCodes.Status429TooManyRequests,
        "AI_BUSY" => StatusCodes.Status409Conflict,
        "AI_PLAN_REQUIRED" or "AI_CONSENT_REQUIRED" or "AI_BIRTH_YEAR_REQUIRED" or AgeGuard.ErrorCode or FeatureService.ErrorCode => StatusCodes.Status403Forbidden,
        "SESSION_NOT_FOUND" or "EXERCISE_NOT_FOUND" => StatusCodes.Status404NotFound,
        _ => StatusCodes.Status400BadRequest
    };

    /// <summary>Vì sao mình sai câu này, hoặc hỏi thêm về câu đó.</summary>
    [HttpPost("explain")]
    [RequiresUnrestrictedBehavior(RestrictedBehavior.Ai)]
    [RequiresSocialAge]
    [ProducesResponseType(typeof(AiExplanationDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Explain([FromBody] AiExplainRequest request, CancellationToken ct)
    {
        var result = await _aiTutorService.ExplainAsync(User.GetUserId(), request, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusOf(result.ErrorCode));
    }

    [HttpPost("sessions/{sessionId:guid}/practice-drill")]
    [RequiresUnrestrictedBehavior(RestrictedBehavior.Ai)]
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
