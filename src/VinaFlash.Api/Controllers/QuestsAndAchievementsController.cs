using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Quests;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/achievements")]
public sealed class AchievementsV2Controller : ControllerBase
{
    private readonly IAchievementAndQuestService _service;

    public AchievementsV2Controller(IAchievementAndQuestService service)
    {
        _service = service;
    }

    [HttpGet("v2")]
    [ProducesResponseType(typeof(IReadOnlyList<Achievement2Dto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var list = await _service.GetAchievementsV2Async(User.GetUserId(), ct);
        return Ok(list);
    }

    [HttpPost("{achievementId:guid}/claim")]
    [EnableRateLimiting("shop-purchase")]
    [ProducesResponseType(typeof(ClaimRewardResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Claim(Guid achievementId, CancellationToken ct)
    {
        var result = await _service.ClaimAchievementRewardAsync(User.GetUserId(), achievementId, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "ACHIEVEMENT_NOT_FOUND"
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }
}

[ApiController]
[Authorize]
[Route("api/quests")]
public sealed class QuestsController : ControllerBase
{
    private readonly IAchievementAndQuestService _service;

    public QuestsController(IAchievementAndQuestService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<QuestProgressDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var list = await _service.GetQuestsAsync(User.GetUserId(), ct);
        return Ok(list);
    }

    [HttpPost("{questId:guid}/claim")]
    [EnableRateLimiting("shop-purchase")]
    [ProducesResponseType(typeof(ClaimRewardResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Claim(Guid questId, CancellationToken ct)
    {
        var result = await _service.ClaimQuestRewardAsync(User.GetUserId(), questId, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode == "QUEST_NOT_FOUND"
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }
}
