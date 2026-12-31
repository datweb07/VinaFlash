using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Economy;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class ShopController : ControllerBase
{
    private readonly IEconomyService _economyService;
    private readonly IValidator<PurchaseShopItemRequest> _purchaseValidator;

    public ShopController(
        IEconomyService economyService,
        IValidator<PurchaseShopItemRequest> purchaseValidator)
    {
        _economyService = economyService;
        _purchaseValidator = purchaseValidator;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ShopItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCatalog(CancellationToken ct)
    {
        var items = await _economyService.GetShopCatalogAsync(User.GetUserId(), ct);
        return Ok(items);
    }

    [HttpPost("purchase")]
    [RequiresUnrestrictedBehavior(RestrictedBehavior.Purchases)]
    [RequiresFeature(FeatureCodes.ShopItems)]
    [EnableRateLimiting("shop-purchase")]
    [ProducesResponseType(typeof(PurchaseShopItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Purchase([FromBody] PurchaseShopItemRequest request, CancellationToken ct)
    {
        var validation = await _purchaseValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var result = await _economyService.PurchaseShopItemAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode switch
            {
                "ITEM_NOT_FOUND" => StatusCodes.Status404NotFound,
                "IDEMPOTENCY_CONFLICT" => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }
}
