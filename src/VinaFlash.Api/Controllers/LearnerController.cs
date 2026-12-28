using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Learner;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers;

/// <summary>Đồng bộ dữ liệu riêng của người học: trí nhớ của Nghé, truyện, chuyện thật, sổ làm được. App trước 1.5.0 không gọi tới đây.</summary>
[ApiController]
[Authorize]
[Route("api/learner")]
public sealed class LearnerController(ILearnerSyncService learner) : ControllerBase
{
    [HttpPost("sync")]
    [RequestSizeLimit(4_000_000)]
    [ProducesResponseType(typeof(LearnerSyncResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Sync([FromBody] LearnerSyncRequest request, CancellationToken ct) =>
        Ok(await learner.SyncAsync(User.GetUserId(), request, ct));
}
