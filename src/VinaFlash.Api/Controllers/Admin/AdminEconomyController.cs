using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/economy")]
public sealed class AdminEconomyController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IEconomyService _economy;
    private readonly IAuditLogService _audit;
    private readonly IDateTimeProvider _clock;

    public AdminEconomyController(
        AppDbContext db,
        IEconomyService economy,
        IAuditLogService audit,
        IDateTimeProvider clock)
    {
        _db = db;
        _economy = economy;
        _audit = audit;
        _clock = clock;
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard([FromQuery] int days = 30, CancellationToken ct = default)
    {
        int windowDays = Math.Clamp(days, 1, 90);
        var since = _clock.UtcNow.AddDays(-windowDays);

        // Cộng ở database: máy chủ nhỏ không nạp nổi mọi giao dịch của 30 ngày vào bộ nhớ
        var sums = await _db.WalletTransactions.AsNoTracking()
            .Where(t => t.CreatedAt >= since)
            .GroupBy(t => new { t.Currency, Issued = t.Amount > 0 })
            .Select(g => new { g.Key.Currency, g.Key.Issued, Sum = g.Sum(t => (long)t.Amount), Count = g.Count() })
            .ToListAsync(ct);
        long Total(CurrencyType currency, bool issued) => Math.Abs(sums.Where(s => s.Currency == currency && s.Issued == issued).Sum(s => s.Sum));

        long coinsIssued = Total(CurrencyType.Coin, true), coinsSpent = Total(CurrencyType.Coin, false);
        long gemsIssued = Total(CurrencyType.Gem, true), gemsSpent = Total(CurrencyType.Gem, false);

        double coinSinkRatio = coinsIssued > 0 ? Math.Round((double)coinsSpent / coinsIssued, 3) : 1.0;
        bool inflationWarning = coinsIssued >= 5000 && coinSinkRatio < 0.25;

        return Ok(new
        {
            windowDays,
            coinsIssued,
            coinsSpent,
            netCoins = coinsIssued - coinsSpent,
            gemsIssued,
            gemsSpent,
            netGems = gemsIssued - gemsSpent,
            coinSinkRatio,
            inflationWarning,
            inflationMessage = inflationWarning
                ? "Cảnh báo lạm phát Xu: tỷ lệ tiêu hao thấp hơn 25% so với lượng phát hành. Cân nhắc thêm vật phẩm Shop hoặc sự kiện đổi quà."
                : "Kinh tế Xu/Kim cương đang trong ngưỡng cân bằng.",
            transactionCount = sums.Sum(s => s.Count)
        });
    }

    [HttpGet("ledger/{userId:guid}")]
    public async Task<IActionResult> GetUserLedger(Guid userId, [FromQuery] int limit = 50, CancellationToken ct = default)
    {
        var wallet = await _economy.GetWalletAsync(userId, ct);
        var transactions = await _economy.GetRecentTransactionsAsync(userId, Math.Clamp(limit, 1, 200), ct);
        return Ok(new { wallet, transactions });
    }

    public sealed record AdminManualAdjustRequest(
        Guid UserId,
        CurrencyType Currency,
        int DeltaAmount,
        string Reason,
        string? IdempotencyKey = null);

    [HttpPost("adjust")]
    public async Task<IActionResult> ManualAdjust([FromBody] AdminManualAdjustRequest request, CancellationToken ct)
    {
        if (request.DeltaAmount is 0 or < -1_000_000 or > 1_000_000 || !Enum.IsDefined(request.Currency))
        {
            return Problem(title: "INVALID_AMOUNT", detail: "Số điều chỉnh phải khác 0 và không quá 1.000.000.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 5)
        {
            return Problem(title: "REASON_REQUIRED", detail: "Bắt buộc nhập lý do tối thiểu 5 ký tự khi điều chỉnh sổ cái.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (!await _db.Users.AnyAsync(u => u.Id == request.UserId, ct))
        {
            return Problem(title: "USER_NOT_FOUND", detail: "Không tìm thấy tài khoản này.", statusCode: StatusCodes.Status404NotFound);
        }

        var adminId = User.GetUserId();
        string idemKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? $"admin_adj:{adminId:N}:{request.UserId:N}:{Guid.NewGuid():N}"
            : request.IdempotencyKey.Trim();

        var result = request.DeltaAmount > 0
            ? await _economy.CreditAsync(
                request.UserId,
                request.Currency,
                request.DeltaAmount,
                WalletTransactionReason.AdminAdjustment,
                idemKey,
                referenceId: adminId.ToString(),
                note: request.Reason.Trim(),
                enforceDailyCoinCap: false,
                ct: ct)
            : await _economy.DebitAsync(
                request.UserId,
                request.Currency,
                Math.Abs(request.DeltaAmount),
                WalletTransactionReason.AdminAdjustment,
                idemKey,
                referenceId: adminId.ToString(),
                note: request.Reason.Trim(),
                ct: ct);

        if (!result.IsSuccess)
        {
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: StatusCodes.Status400BadRequest);
        }

        await _audit.RecordAsync(
            adminId,
            "ECONOMY_MANUAL_ADJUST",
            "Wallet",
            request.UserId.ToString(),
            new { request.Currency, request.DeltaAmount, reason = request.Reason.Trim(), transactionId = result.Value!.Id },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            ct);

        return Ok(result.Value);
    }

    [HttpGet("shop-items")]
    public async Task<IActionResult> ListShopItems(CancellationToken ct)
    {
        var items = await _db.ShopItems.AsNoTracking()
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Name)
            .ToListAsync(ct);
        return Ok(items);
    }

    public sealed record AdminUpsertShopItemRequest(
        string Code,
        string Name,
        string Description,
        ShopItemCategory Category,
        CurrencyType Currency,
        int Price,
        int? MaxPerUser,
        int? MaxOwnedQuantity,
        bool IsActive,
        int SortOrder,
        string? IconKey);

    /// <summary>Thêm và sửa cùng một luật: giá gõ nhầm số âm mà tự thành 0 là cho không món đồ.</summary>
    private ObjectResult? InvalidItem(AdminUpsertShopItemRequest request)
    {
        bool valid = request.Code?.Trim() is { Length: > 0 and <= 80 }
            && request.Name?.Trim() is { Length: > 0 and <= 140 }
            && (request.Description?.Trim().Length ?? 0) <= 500
            && (request.IconKey?.Trim().Length ?? 0) <= 80
            && request.Price >= 0
            && (request.MaxPerUser is null or > 0)
            && (request.MaxOwnedQuantity is null or > 0)
            && Enum.IsDefined(request.Category)
            && Enum.IsDefined(request.Currency);
        return valid ? null : Problem(title: "INVALID_SHOP_ITEM", detail: "Mã, tên vật phẩm và giá không hợp lệ.", statusCode: StatusCodes.Status400BadRequest);
    }

    [HttpPost("shop-items")]
    public async Task<IActionResult> CreateShopItem([FromBody] AdminUpsertShopItemRequest request, CancellationToken ct)
    {
        if (InvalidItem(request) is { } error) return error;

        bool exists = await _db.ShopItems.AnyAsync(i => i.Code == request.Code.Trim(), ct);
        if (exists)
        {
            return Problem(title: "DUPLICATE_CODE", detail: "Mã vật phẩm đã tồn tại.", statusCode: StatusCodes.Status409Conflict);
        }

        var now = _clock.UtcNow;
        var item = new ShopItem
        {
            Code = request.Code.Trim(),
            Name = request.Name.Trim(),
            Description = request.Description?.Trim() ?? string.Empty,
            Category = request.Category,
            Currency = request.Currency,
            Price = request.Price,
            MaxPerUser = request.MaxPerUser,
            MaxOwnedQuantity = request.MaxOwnedQuantity,
            IsActive = request.IsActive,
            SortOrder = request.SortOrder,
            IconKey = request.IconKey ?? "gift_box",
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.ShopItems.Add(item);
        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(
            User.GetUserId(), "SHOP_ITEM_CREATE", "ShopItem", item.Id.ToString(),
            new { item.Code, item.Name, item.Price, item.Currency },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return StatusCode(StatusCodes.Status201Created, item);
    }

    [HttpPut("shop-items/{itemId:guid}")]
    public async Task<IActionResult> UpdateShopItem(Guid itemId, [FromBody] AdminUpsertShopItemRequest request, CancellationToken ct)
    {
        var item = await _db.ShopItems.FirstOrDefaultAsync(i => i.Id == itemId, ct);
        if (item is null)
        {
            return NotFound();
        }

        if (InvalidItem(request) is { } error) return error;

        item.Name = request.Name.Trim();
        item.Description = request.Description?.Trim() ?? string.Empty;
        item.Category = request.Category;
        item.Currency = request.Currency;
        item.Price = request.Price;
        item.MaxPerUser = request.MaxPerUser;
        item.MaxOwnedQuantity = request.MaxOwnedQuantity;
        item.IsActive = request.IsActive;
        item.SortOrder = request.SortOrder;
        if (!string.IsNullOrWhiteSpace(request.IconKey)) item.IconKey = request.IconKey.Trim();
        item.MarkUpdated(_clock.UtcNow);

        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(
            User.GetUserId(), "SHOP_ITEM_UPDATE", "ShopItem", item.Id.ToString(),
            new { item.Code, item.Price, item.IsActive },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(item);
    }
}
