using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Infrastructure.Server.Releases;

namespace VinaFlash.Api.Controllers.Admin;

/// <summary>Trang Phiên bản: báo bản nào, cho hệ máy nào, hệ điều hành được hỗ trợ và sổ theo dõi cửa hàng.</summary>
[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/releases")]
public sealed class AdminReleasesController(IReleaseService releases) : ControllerBase
{
    public sealed record ReasonRequest(string? Reason);

    private Guid Me => User.GetUserId();
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Lần mở trang đầu tiên cũng là lần lấy danh sách đầu tiên: mọi bản đã có trên GitHub được coi là đang báo.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ReleaseBoard), StatusCodes.Status200OK)]
    public async Task<IActionResult> Board(CancellationToken ct)
    {
        await releases.SyncAsync(force: false, ct);
        return Ok(await releases.BoardAsync(ct));
    }

    [HttpPost("sync")]
    [ProducesResponseType(typeof(ReleaseBoard), StatusCodes.Status200OK)]
    public async Task<IActionResult> Sync(CancellationToken ct) => await releases.SyncAsync(force: true, ct)
        ? Ok(await releases.BoardAsync(ct))
        : Problem(title: "GITHUB_UNAVAILABLE", detail: "GitHub chưa trả lời. Dữ liệu lần trước vẫn được giữ nguyên.", statusCode: StatusCodes.Status502BadGateway);

    [HttpPut("settings")]
    public async Task<IActionResult> Settings([FromBody] ReleaseSettings request, CancellationToken ct)
    {
        await releases.SaveSettingsAsync(Me, request, Ip, ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/state")]
    public async Task<IActionResult> State(Guid id, [FromBody] SaveReleaseState request, CancellationToken ct) => Answer(await releases.SetStateAsync(Me, id, request, Ip, ct));

    [HttpPost("{id:guid}/revert")]
    public async Task<IActionResult> Revert(Guid id, [FromBody] ReasonRequest request, CancellationToken ct)
    {
        var result = await releases.RevertAsync(Me, id, request.Reason, Ip, ct);
        return result.IsSuccess ? Ok(new { version = result.Value }) : Answer(result);
    }

    [HttpPut("versions/{version}/notes")]
    public async Task<IActionResult> Notes(string version, [FromBody] SaveReleaseNotes request, CancellationToken ct) => Answer(await releases.SaveNotesAsync(Me, version, request, Ip, ct));

    [HttpPut("platforms/{platform}/support")]
    public async Task<IActionResult> Support(string platform, [FromBody] SaveSupport request, CancellationToken ct) => Answer(await releases.SaveSupportAsync(Me, platform, request, Ip, ct));

    [HttpPut("platforms/{platform}/nudge")]
    public async Task<IActionResult> Nudge(string platform, [FromBody] SaveNudge request, CancellationToken ct) => Answer(await releases.SaveNudgeAsync(Me, platform, request, Ip, ct));

    [HttpPost("stores")]
    public async Task<IActionResult> AddStore([FromBody] SaveStore request, CancellationToken ct) => Answer(await releases.SaveStoreAsync(Me, null, request, Ip, ct));

    [HttpPut("stores/{id:guid}")]
    public async Task<IActionResult> EditStore(Guid id, [FromBody] SaveStore request, CancellationToken ct) => Answer(await releases.SaveStoreAsync(Me, id, request, Ip, ct));

    [HttpDelete("stores/{id:guid}")]
    public async Task<IActionResult> DeleteStore(Guid id, CancellationToken ct) => await releases.DeleteStoreAsync(Me, id, Ip, ct) ? NoContent() : NotFound();

    private IActionResult Answer<T>(Result<T> result) => result.IsSuccess
        ? NoContent()
        : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: result.ErrorCode switch
        {
            "RELEASE_NOT_FOUND" or "STORE_NOT_FOUND" => StatusCodes.Status404NotFound,
            "DATA_CHANGED" or "NO_EARLIER_VERSION" or "RELEASE_NO_FILES" or "MINIMUM_TOO_HIGH" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        });
}
