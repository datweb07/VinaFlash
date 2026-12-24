using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Application.RichContent;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/content")]
public sealed class RichContentController : ControllerBase
{
    private readonly IRichContentService _richContentService;

    public RichContentController(IRichContentService richContentService)
    {
        _richContentService = richContentService;
    }

    [HttpGet("stories")]
    [ProducesResponseType(typeof(IReadOnlyList<StoryReadingSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStories([FromQuery] CefrLevel? level, CancellationToken ct)
    {
        var list = await _richContentService.GetStoriesAsync(level, ct);
        return Ok(list);
    }

    [HttpGet("stories/{storyId:guid}")]
    [ProducesResponseType(typeof(StoryReadingDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStoryDetail(Guid storyId, CancellationToken ct)
    {
        var result = await _richContentService.GetStoryDetailAsync(storyId, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(result.Value);
    }

    [HttpGet("dictionary")]
    [ProducesResponseType(typeof(DictionaryLookupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> LookupWord([FromQuery] string word, CancellationToken ct)
    {
        var result = await _richContentService.LookupWordAsync(word, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(result.Value);
    }

    [HttpGet("daily-spotlight")]
    [ProducesResponseType(typeof(DailySpotlightDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDailySpotlight(CancellationToken ct)
    {
        var spotlight = await _richContentService.GetDailySpotlightAsync(ct);
        return Ok(spotlight);
    }

    [HttpGet("offline-packs")]
    [ProducesResponseType(typeof(IReadOnlyList<OfflineContentPackDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOfflinePacks(CancellationToken ct)
    {
        var packs = await _richContentService.GetOfflinePacksAsync(ct);
        return Ok(packs);
    }

    [HttpGet("offline-packs/{packId}/download")]
    [ProducesResponseType(typeof(OfflineContentPackPayloadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadOfflinePack(string packId, CancellationToken ct)
    {
        var result = await _richContentService.DownloadOfflinePackAsync(packId, ct);
        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(result.Value);
    }
}
