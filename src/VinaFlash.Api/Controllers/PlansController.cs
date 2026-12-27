using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaFlash.Api.Extensions;
using VinaFlash.Api.Startup;
using VinaFlash.Application.Common;
using VinaFlash.Application.Plans;

namespace VinaFlash.Api.Controllers;

/// <summary>Gói Pro, Max: xem, dùng thử và dùng quyền lợi. Mua thì đi chung đường đơn hàng ở api/payments.</summary>
[ApiController]
[Authorize]
[Route("api/plans")]
public sealed class PlansController : ControllerBase
{
    private readonly IPlanService _plans;
    private readonly IEntitlementService _entitlements;

    public PlansController(IPlanService plans, IEntitlementService entitlements)
    {
        _plans = plans;
        _entitlements = entitlements;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PlanCatalogDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Catalog(CancellationToken ct) => Ok(await _plans.GetCatalogAsync(User.GetUserId(), User.IsInRole(AppRoles.Admin), ct));

    [HttpGet("mine")]
    [ProducesResponseType(typeof(Entitlements), StatusCodes.Status200OK)]
    public async Task<IActionResult> Mine(CancellationToken ct) => Ok(await _entitlements.GetAsync(User.GetUserId(), ct));

    [HttpGet("{productId:guid}/quote")]
    [ProducesResponseType(typeof(PlanQuoteDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Quote(Guid productId, CancellationToken ct) => Answer(await _plans.QuoteAsync(User.GetUserId(), productId, ct));

    [HttpPost("trial")]
    [EnableRateLimiting(RateLimitingSetup.PaymentCreate)]
    [ProducesResponseType(typeof(Entitlements), StatusCodes.Status200OK)]
    public async Task<IActionResult> Trial(CancellationToken ct) => Answer(await _plans.StartTrialAsync(User.GetUserId(), ct));

    [HttpGet("streak-repair")]
    [ProducesResponseType(typeof(StreakRepairDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Repairable(CancellationToken ct) => Ok(await _plans.GetRepairAsync(User.GetUserId(), ct));

    [HttpPost("streak-repair")]
    [EnableRateLimiting(RateLimitingSetup.PaymentCreate)]
    [ProducesResponseType(typeof(StreakRepairDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Repair(CancellationToken ct) => Answer(await _plans.RepairStreakAsync(User.GetUserId(), ct));

    private IActionResult Answer<T>(Result<T> result) => result.IsSuccess
        ? Ok(result.Value)
        : Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: result.ErrorCode switch
        {
            "PACKAGE_NOT_FOUND" => StatusCodes.Status404NotFound,
            "AGE_RESTRICTED" or "PLAN_REQUIRED" or VinaFlash.Infrastructure.Server.Features.FeatureService.ErrorCode => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status409Conflict
        });
}
