using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaFlash.Api.Extensions;
using VinaFlash.Api.Startup;
using VinaFlash.Application.Energy;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers;

/// <summary>Năng lượng của người đang đăng nhập. App bản cũ không gọi tới đây và vẫn học, nộp bài như trước.</summary>
[ApiController]
[Authorize]
[Route("api/energy")]
public sealed class EnergyController : ControllerBase
{
    private readonly IEnergyService _energy;

    public EnergyController(IEnergyService energy) => _energy = energy;

    [HttpGet]
    [ProducesResponseType(typeof(EnergyDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await _energy.GetAsync(User.GetUserId(), ct));

    [HttpPost("start")]
    [EnableRateLimiting(RateLimitingSetup.EnergyChange)]
    [ProducesResponseType(typeof(StartLessonResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Start([FromBody] StartLessonRequest request, CancellationToken ct)
    {
        var result = await _energy.StartLessonAsync(User.GetUserId(), request, ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("refund")]
    [EnableRateLimiting(RateLimitingSetup.EnergyChange)]
    [ProducesResponseType(typeof(EnergyDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refund([FromBody] RefundLessonRequest request, CancellationToken ct) =>
        Ok(await _energy.RefundLessonAsync(User.GetUserId(), request.LessonId, ct));

    [HttpPost("buy")]
    [RequiresUnrestrictedBehavior(RestrictedBehavior.Purchases)]
    [EnableRateLimiting(RateLimitingSetup.ShopPurchase)]
    [ProducesResponseType(typeof(EnergyDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Buy([FromBody] BuyEnergyRequest request, CancellationToken ct)
    {
        var result = await _energy.BuyAsync(User.GetUserId(), request, ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.ErrorCode, result.ErrorMessage);
    }

    [HttpPost("sync")]
    [EnableRateLimiting(RateLimitingSetup.EnergyChange)]
    [ProducesResponseType(typeof(EnergyDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Sync([FromBody] SyncEnergyRequest request, CancellationToken ct) =>
        Ok(await _energy.SyncAsync(User.GetUserId(), request.Entries ?? [], ct));

    private ObjectResult Failure(string? code, string? message) =>
        Problem(title: code, detail: message, statusCode: code == "LESSON_NOT_FOUND" ? StatusCodes.Status404NotFound : StatusCodes.Status409Conflict);
}
