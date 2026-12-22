using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Economy;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class WalletController : ControllerBase
{
    private readonly IEconomyService _economyService;

    public WalletController(IEconomyService economyService)
    {
        _economyService = economyService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(WalletDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWallet(CancellationToken ct)
    {
        var wallet = await _economyService.GetWalletAsync(User.GetUserId(), ct);
        return Ok(wallet);
    }

    [HttpGet("transactions")]
    [ProducesResponseType(typeof(IReadOnlyList<WalletTransactionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTransactions([FromQuery] int limit = 30, CancellationToken ct = default)
    {
        var transactions = await _economyService.GetRecentTransactionsAsync(User.GetUserId(), limit, ct);
        return Ok(transactions);
    }

    [HttpGet("inventory")]
    [ProducesResponseType(typeof(IReadOnlyList<InventoryItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInventory(CancellationToken ct)
    {
        var inventory = await _economyService.GetInventoryAsync(User.GetUserId(), ct);
        return Ok(inventory);
    }
}
