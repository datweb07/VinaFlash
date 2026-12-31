using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>
/// Nguồn sự thật phía server cho toàn bộ kinh tế (Xu, Kim cương, Sổ cái bất biến, Cửa hàng & Túi đồ).
/// Bảo vệ race condition bằng 3 lớp: per-user lock + DB transaction + Optimistic Concurrency (RowVersion) + Unique IdempotencyKey.
/// </summary>
public sealed class EconomyService : IEconomyService
{
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> UserLocks = new();

    private readonly AppDbContext _db;
    private readonly IXpStreakCalculator _streakCalculator;
    private readonly IDateTimeProvider _clock;

    public EconomyService(
        AppDbContext db,
        IXpStreakCalculator streakCalculator,
        IDateTimeProvider clock)
    {
        _db = db;
        _streakCalculator = streakCalculator;
        _clock = clock;
    }

    public async Task<WalletDto> GetWalletAsync(Guid userId, CancellationToken ct = default)
    {
        var wallet = await GetOrCreateWalletAsync(userId, ct);
        var settings = await GetFormulaSettingsAsync(ct);
        var timeZoneId = await GetUserTimeZoneIdAsync(userId, ct);
        int coinsEarnedToday = await GetCoinsEarnedTodayAsync(userId, timeZoneId, ct);
        int streakFreezes = await GetStreakFreezeCountAsync(userId, ct);

        return new WalletDto(
            Coins: wallet.Coins,
            Gems: wallet.Gems,
            CoinsEarnedToday: coinsEarnedToday,
            DailyCoinEarnCap: settings.DailyCoinEarnCap,
            StreakFreezeCount: streakFreezes,
            UpdatedAtUtc: wallet.UpdatedAt);
    }

    public async Task<IReadOnlyList<WalletTransactionDto>> GetRecentTransactionsAsync(
        Guid userId,
        int limit = 30,
        CancellationToken ct = default)
    {
        int safeLimit = Math.Clamp(limit, 1, 100);
        return await _db.WalletTransactions
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .Take(safeLimit)
            .Select(t => new WalletTransactionDto(
                t.Id,
                t.Currency,
                t.Amount,
                t.BalanceAfter,
                t.Reason,
                t.ReferenceId,
                t.Note,
                t.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ShopItemDto>> GetShopCatalogAsync(Guid userId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var items = await _db.ShopItems
            .AsNoTracking()
            .Where(i => i.IsActive)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Name)
            .ToListAsync(ct);

        var inventoryMap = await _db.UserInventoryItems
            .AsNoTracking()
            .Where(u => u.UserId == userId && u.Quantity > 0 && (u.ExpiresAtUtc == null || u.ExpiresAtUtc > now))
            .ToDictionaryAsync(u => u.ShopItemId, u => u.Quantity, ct);

        var purchaseCounts = await _db.WalletTransactions
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.Reason == WalletTransactionReason.ShopPurchase && t.ReferenceId != null)
            .GroupBy(t => t.ReferenceId!)
            .Select(g => new { ReferenceId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ReferenceId, x => x.Count, ct);

        var result = new List<ShopItemDto>(items.Count);
        foreach (var item in items)
        {
            int owned = inventoryMap.GetValueOrDefault(item.Id, 0);
            int purchased = purchaseCounts.GetValueOrDefault(item.Id.ToString(), 0);
            var (canPurchase, reason) = EvaluatePurchaseEligibility(item, owned, purchased, 1, now);

            result.Add(new ShopItemDto(
                Id: item.Id,
                Code: item.Code,
                Name: item.Name,
                Description: item.Description,
                Category: item.Category,
                Currency: item.Currency,
                Price: item.Price,
                MaxPerUser: item.MaxPerUser,
                MaxOwnedQuantity: item.MaxOwnedQuantity,
                DurationMinutes: item.DurationMinutes,
                IconKey: item.IconKey,
                StartsAtUtc: item.StartsAtUtc,
                EndsAtUtc: item.EndsAtUtc,
                OwnedQuantity: owned,
                PurchasedCount: purchased,
                CanPurchase: canPurchase,
                UnavailableReason: reason));
        }

        return result;
    }

    public async Task<IReadOnlyList<InventoryItemDto>> GetInventoryAsync(Guid userId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        return await _db.UserInventoryItems
            .AsNoTracking()
            .Include(u => u.ShopItem)
            .Where(u => u.UserId == userId && u.Quantity > 0 && (u.ExpiresAtUtc == null || u.ExpiresAtUtc > now) && u.ShopItem != null)
            .OrderBy(u => u.ShopItem!.SortOrder)
            .Select(u => new InventoryItemDto(
                u.ShopItemId,
                u.ShopItem!.Code,
                u.ShopItem.Name,
                u.ShopItem.Category,
                u.ShopItem.IconKey,
                u.Quantity,
                u.ExpiresAtUtc))
            .ToListAsync(ct);
    }

    public async Task<Result<WalletTransactionDto>> CreditAsync(
        Guid userId,
        CurrencyType currency,
        int amount,
        WalletTransactionReason reason,
        string idempotencyKey,
        string? referenceId = null,
        string? note = null,
        bool enforceDailyCoinCap = true,
        CancellationToken ct = default)
    {
        if (amount <= 0)
        {
            return Result<WalletTransactionDto>.Failure("INVALID_AMOUNT", "Số tiền cộng phải lớn hơn 0.");
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Result<WalletTransactionDto>.Failure("INVALID_IDEMPOTENCY_KEY", "Thiếu IdempotencyKey.");
        }

        var userLock = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await userLock.WaitAsync(ct);
        try
        {
            var existing = await _db.WalletTransactions
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.IdempotencyKey == idempotencyKey, ct);

            if (existing is not null)
            {
                if (existing.UserId != userId)
                {
                    return Result<WalletTransactionDto>.Failure("IDEMPOTENCY_CONFLICT", "IdempotencyKey đã thuộc về người dùng khác.");
                }

                return Result<WalletTransactionDto>.Success(ToDto(existing));
            }

            int actualAmount = amount;
            if (currency == CurrencyType.Coin && enforceDailyCoinCap)
            {
                var settings = await GetFormulaSettingsAsync(ct);
                var tz = await GetUserTimeZoneIdAsync(userId, ct);
                int earnedToday = await GetCoinsEarnedTodayAsync(userId, tz, ct);
                int remaining = Math.Max(0, settings.DailyCoinEarnCap - earnedToday);
                actualAmount = Math.Min(amount, remaining);

                if (actualAmount <= 0)
                {
                    return Result<WalletTransactionDto>.Failure("DAILY_COIN_CAP_REACHED", "Bạn đã đạt giới hạn nhận xu trong ngày hôm nay.");
                }
            }

            var now = _clock.UtcNow;
            var wallet = await GetOrCreateWalletInternalAsync(userId, now, ct);

            if (currency == CurrencyType.Coin)
            {
                wallet.Coins += actualAmount;
            }
            else
            {
                wallet.Gems += actualAmount;
            }

            int balanceAfter = currency == CurrencyType.Coin ? wallet.Coins : wallet.Gems;
            wallet.RowVersion += 1;
            wallet.MarkUpdated(now);

            var ledgerEntry = new WalletTransaction
            {
                WalletId = wallet.Id,
                UserId = userId,
                Currency = currency,
                Amount = actualAmount,
                BalanceAfter = balanceAfter,
                Reason = reason,
                ReferenceId = referenceId,
                IdempotencyKey = idempotencyKey.Trim(),
                Note = note,
                CreatedAt = now,
                UpdatedAt = now
            };

            _db.WalletTransactions.Add(ledgerEntry);
            await _db.SaveChangesAsync(ct);

            return Result<WalletTransactionDto>.Success(ToDto(ledgerEntry));
        }
        finally
        {
            userLock.Release();
        }
    }

    public async Task<Result<WalletTransactionDto>> DebitAsync(
        Guid userId,
        CurrencyType currency,
        int amount,
        WalletTransactionReason reason,
        string idempotencyKey,
        string? referenceId = null,
        string? note = null,
        CancellationToken ct = default)
    {
        if (amount <= 0)
        {
            return Result<WalletTransactionDto>.Failure("INVALID_AMOUNT", "Số tiền trừ phải lớn hơn 0.");
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Result<WalletTransactionDto>.Failure("INVALID_IDEMPOTENCY_KEY", "Thiếu IdempotencyKey.");
        }

        var userLock = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await userLock.WaitAsync(ct);
        try
        {
            var existing = await _db.WalletTransactions
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.IdempotencyKey == idempotencyKey, ct);

            if (existing is not null)
            {
                if (existing.UserId != userId)
                {
                    return Result<WalletTransactionDto>.Failure("IDEMPOTENCY_CONFLICT", "IdempotencyKey đã thuộc về người dùng khác.");
                }

                return Result<WalletTransactionDto>.Success(ToDto(existing));
            }

            var now = _clock.UtcNow;
            var wallet = await GetOrCreateWalletInternalAsync(userId, now, ct);

            int currentBalance = currency == CurrencyType.Coin ? wallet.Coins : wallet.Gems;
            if (currentBalance < amount)
            {
                return Result<WalletTransactionDto>.Failure(
                    "INSUFFICIENT_BALANCE",
                    currency == CurrencyType.Coin
                        ? "Số dư xu không đủ để thực hiện giao dịch này."
                        : "Số dư kim cương không đủ để thực hiện giao dịch này.");
            }

            if (currency == CurrencyType.Coin)
            {
                wallet.Coins -= amount;
            }
            else
            {
                wallet.Gems -= amount;
            }

            int balanceAfter = currency == CurrencyType.Coin ? wallet.Coins : wallet.Gems;
            wallet.RowVersion += 1;
            wallet.MarkUpdated(now);

            var ledgerEntry = new WalletTransaction
            {
                WalletId = wallet.Id,
                UserId = userId,
                Currency = currency,
                Amount = -amount,
                BalanceAfter = balanceAfter,
                Reason = reason,
                ReferenceId = referenceId,
                IdempotencyKey = idempotencyKey.Trim(),
                Note = note,
                CreatedAt = now,
                UpdatedAt = now
            };

            _db.WalletTransactions.Add(ledgerEntry);
            await _db.SaveChangesAsync(ct);

            return Result<WalletTransactionDto>.Success(ToDto(ledgerEntry));
        }
        finally
        {
            userLock.Release();
        }
    }

    public async Task<Result<PurchaseShopItemResponse>> PurchaseShopItemAsync(
        Guid userId,
        PurchaseShopItemRequest request,
        CancellationToken ct = default)
    {
        string idempotencyKey = $"shop_purchase:{request.IdempotencyKey:N}";

        var userLock = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await userLock.WaitAsync(ct);
        try
        {
            // 1. Kiểm tra idempotency trước tiên
            var existingTx = await _db.WalletTransactions
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.IdempotencyKey == idempotencyKey, ct);

            if (existingTx is not null)
            {
                if (existingTx.UserId != userId)
                {
                    return Result<PurchaseShopItemResponse>.Failure("IDEMPOTENCY_CONFLICT", "Mã giao dịch đã thuộc về người dùng khác.");
                }

                var catalogAfter = await GetShopCatalogAsync(userId, ct);
                var existingItemDto = catalogAfter.FirstOrDefault(i => i.Id == request.ShopItemId);
                if (existingItemDto is null)
                {
                    return Result<PurchaseShopItemResponse>.Failure("ITEM_NOT_FOUND", "Vật phẩm không còn tồn tại.");
                }

                var walletSnapshot = await GetWalletAsync(userId, ct);
                int paidAmount = Math.Abs(existingTx.Amount);
                int qty = existingItemDto.Price > 0 ? Math.Max(1, paidAmount / existingItemDto.Price) : request.Quantity;

                return Result<PurchaseShopItemResponse>.Success(new PurchaseShopItemResponse(
                    TransactionId: existingTx.Id,
                    IsDuplicate: true,
                    Item: existingItemDto,
                    QuantityPurchased: qty,
                    TotalPricePaid: paidAmount,
                    Currency: existingTx.Currency,
                    Wallet: walletSnapshot));
            }

            // 2. Xác thực vật phẩm và điều kiện bán
            var now = _clock.UtcNow;
            var item = await _db.ShopItems
                .AsNoTracking()
                .FirstOrDefaultAsync(i => i.Id == request.ShopItemId && i.IsActive, ct);

            if (item is null)
            {
                return Result<PurchaseShopItemResponse>.Failure("ITEM_NOT_FOUND", "Vật phẩm không tồn tại hoặc đã ngừng bán.");
            }


            var inventory = await _db.UserInventoryItems.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.UserId == userId && u.ShopItemId == item.Id, ct);

            bool available = inventory is { IsDeleted: false, Quantity: > 0 } && (inventory.ExpiresAtUtc is null || inventory.ExpiresAtUtc > now);
            int currentOwned = available ? inventory!.Quantity : 0;
            int purchasedCount = await _db.WalletTransactions
                .AsNoTracking()
                .CountAsync(t =>
                    t.UserId == userId &&
                    t.Reason == WalletTransactionReason.ShopPurchase &&
                    t.ReferenceId == item.Id.ToString(), ct);

            var (canPurchase, unavailableReason) = EvaluatePurchaseEligibility(
                item, currentOwned, purchasedCount, request.Quantity, now);

            if (!canPurchase)
            {
                return Result<PurchaseShopItemResponse>.Failure("PURCHASE_LIMIT_REACHED", unavailableReason ?? "Không thể mua vật phẩm này.");
            }

            int totalPrice = checked(item.Price * request.Quantity);
            var wallet = await GetOrCreateWalletInternalAsync(userId, now, ct);

            int currentBalance = item.Currency == CurrencyType.Coin ? wallet.Coins : wallet.Gems;
            if (currentBalance < totalPrice)
            {
                return Result<PurchaseShopItemResponse>.Failure(
                    "INSUFFICIENT_BALANCE",
                    item.Currency == CurrencyType.Coin
                        ? $"Bạn cần {totalPrice} xu nhưng hiện chỉ có {currentBalance} xu."
                        : $"Bạn cần {totalPrice} kim cương nhưng hiện chỉ có {currentBalance} kim cương.");
            }

            // 3. Trừ ví + ghi sổ cái bất biến + cộng túi đồ trong cùng 1 SaveChanges (EF tự bọc transaction, tự thử lại an toàn)
            if (item.Currency == CurrencyType.Coin)
            {
                wallet.Coins -= totalPrice;
            }
            else
            {
                wallet.Gems -= totalPrice;
            }

            int balanceAfter = item.Currency == CurrencyType.Coin ? wallet.Coins : wallet.Gems;
            wallet.RowVersion += 1;
            wallet.MarkUpdated(now);

            var ledgerEntry = new WalletTransaction
            {
                WalletId = wallet.Id,
                UserId = userId,
                Currency = item.Currency,
                Amount = -totalPrice,
                BalanceAfter = balanceAfter,
                Reason = WalletTransactionReason.ShopPurchase,
                ReferenceId = item.Id.ToString(),
                IdempotencyKey = idempotencyKey,
                Note = $"Mua {request.Quantity}x {item.Name}",
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.WalletTransactions.Add(ledgerEntry);

            DateTime? expiresAt = item.DurationMinutes.HasValue
                ? (available && inventory!.ExpiresAtUtc > now ? inventory.ExpiresAtUtc.Value : now).AddMinutes((double)item.DurationMinutes.Value * request.Quantity)
                : available ? inventory!.ExpiresAtUtc : null;

            if (inventory is null)
            {
                inventory = new UserInventoryItem
                {
                    UserId = userId,
                    ShopItemId = item.Id,
                    Quantity = request.Quantity,
                    ExpiresAtUtc = expiresAt,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _db.UserInventoryItems.Add(inventory);
            }
            else
            {
                inventory.Quantity = currentOwned + request.Quantity;
                inventory.IsDeleted = false;
                inventory.ExpiresAtUtc = expiresAt;
                inventory.MarkUpdated(now);
            }

            await _db.SaveChangesAsync(ct);

            var updatedWallet = await GetWalletAsync(userId, ct);
            var (canBuyMore, nextReason) = EvaluatePurchaseEligibility(
                item, inventory.Quantity, purchasedCount + 1, 1, now);

            var itemDto = new ShopItemDto(
                Id: item.Id,
                Code: item.Code,
                Name: item.Name,
                Description: item.Description,
                Category: item.Category,
                Currency: item.Currency,
                Price: item.Price,
                MaxPerUser: item.MaxPerUser,
                MaxOwnedQuantity: item.MaxOwnedQuantity,
                DurationMinutes: item.DurationMinutes,
                IconKey: item.IconKey,
                StartsAtUtc: item.StartsAtUtc,
                EndsAtUtc: item.EndsAtUtc,
                OwnedQuantity: inventory.Quantity,
                PurchasedCount: purchasedCount + 1,
                CanPurchase: canBuyMore,
                UnavailableReason: nextReason);

            return Result<PurchaseShopItemResponse>.Success(new PurchaseShopItemResponse(
                TransactionId: ledgerEntry.Id,
                IsDuplicate: false,
                Item: itemDto,
                QuantityPurchased: request.Quantity,
                TotalPricePaid: totalPrice,
                Currency: item.Currency,
                Wallet: updatedWallet));
        }
        finally
        {
            userLock.Release();
        }
    }

    public async Task<bool> TryConsumeStreakFreezeAsync(Guid userId, CancellationToken ct = default)
    {
        var userLock = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await userLock.WaitAsync(ct);
        try
        {
            var now = _clock.UtcNow;
            var freezeItem = await _db.UserInventoryItems
                .Include(u => u.ShopItem)
                .FirstOrDefaultAsync(u =>
                    u.UserId == userId &&
                    u.Quantity > 0 && (u.ExpiresAtUtc == null || u.ExpiresAtUtc > now) &&
                    u.ShopItem != null &&
                    u.ShopItem.Category == ShopItemCategory.StreakFreeze, ct);

            if (freezeItem is null)
            {
                return false;
            }

            freezeItem.Quantity -= 1;
            freezeItem.MarkUpdated(_clock.UtcNow);
            await _db.SaveChangesAsync(ct);
            return true;
        }
        finally
        {
            userLock.Release();
        }
    }

    public async Task<int> GetStreakFreezeCountAsync(Guid userId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        return await _db.UserInventoryItems
            .AsNoTracking()
            .Where(u =>
                u.UserId == userId &&
                u.Quantity > 0 && (u.ExpiresAtUtc == null || u.ExpiresAtUtc > now) &&
                u.ShopItem != null &&
                u.ShopItem.Category == ShopItemCategory.StreakFreeze)
            .SumAsync(u => u.Quantity, ct);
    }

    public async Task<EconomyFormulaSettings> GetFormulaSettingsAsync(CancellationToken ct = default)
    {
        var raw = await _db.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == EconomyFormulaSettings.AppSettingKey)
            .Select(s => s.ValueJson)
            .FirstOrDefaultAsync(ct);

        return EconomyFormulaSettings.FromJsonOrDefault(raw);
    }

    private async Task<Wallet> GetOrCreateWalletAsync(Guid userId, CancellationToken ct)
    {
        var existing = await _db.Wallets.AsNoTracking().FirstOrDefaultAsync(w => w.UserId == userId, ct);
        if (existing is not null)
        {
            return existing;
        }

        var userLock = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await userLock.WaitAsync(ct);
        try
        {
            var now = _clock.UtcNow;
            var wallet = await GetOrCreateWalletInternalAsync(userId, now, ct);
            return wallet;
        }
        finally
        {
            userLock.Release();
        }
    }

    private async Task<Wallet> GetOrCreateWalletInternalAsync(Guid userId, DateTime now, CancellationToken ct)
    {
        var wallet = await _db.Wallets.FirstOrDefaultAsync(w => w.UserId == userId, ct);
        if (wallet is not null)
        {
            return wallet;
        }

        wallet = new Wallet
        {
            UserId = userId,
            Coins = 0,
            Gems = 0,
            RowVersion = 0,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.Wallets.Add(wallet);
        await _db.SaveChangesAsync(ct);
        return wallet;
    }

    private async Task<string> GetUserTimeZoneIdAsync(Guid userId, CancellationToken ct)
    {
        return await _db.UserProfileStats
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => s.TimeZoneId)
            .FirstOrDefaultAsync(ct) ?? UserProfileStats.DefaultTimeZoneId;
    }

    private async Task<int> GetCoinsEarnedTodayAsync(Guid userId, string timeZoneId, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var todayLocal = _streakCalculator.ResolveLocalDate(now, timeZoneId);
        var windowStartUtc = now.Date.AddHours(-14);

        var recentCredits = await _db.WalletTransactions
            .AsNoTracking()
            .Where(t =>
                t.UserId == userId &&
                t.Currency == CurrencyType.Coin &&
                t.Amount > 0 &&
                t.CreatedAt >= windowStartUtc)
            .Select(t => new { t.CreatedAt, t.Amount })
            .ToListAsync(ct);

        return recentCredits
            .Where(t => _streakCalculator.ResolveLocalDate(t.CreatedAt, timeZoneId) == todayLocal)
            .Sum(t => t.Amount);
    }

    private static (bool CanPurchase, string? Reason) EvaluatePurchaseEligibility(
        ShopItem item,
        int currentOwned,
        int purchasedCount,
        int requestedQty,
        DateTime nowUtc)
    {
        if (!item.IsActive)
        {
            return (false, "Vật phẩm tạm ngừng bán.");
        }

        if (item.StartsAtUtc.HasValue && nowUtc < item.StartsAtUtc.Value)
        {
            return (false, "Vật phẩm chưa tới thời gian mở bán.");
        }

        if (item.EndsAtUtc.HasValue && nowUtc > item.EndsAtUtc.Value)
        {
            return (false, "Vật phẩm đã hết thời hạn bán.");
        }

        if (item.MaxPerUser.HasValue && purchasedCount + requestedQty > item.MaxPerUser.Value)
        {
            return (false, "Bạn đã đạt giới hạn mua vật phẩm này.");
        }

        if (item.MaxOwnedQuantity.HasValue && currentOwned + requestedQty > item.MaxOwnedQuantity.Value)
        {
            return (false, $"Bạn chỉ có thể giữ tối đa {item.MaxOwnedQuantity.Value} vật phẩm này trong túi.");
        }

        return (true, null);
    }

    private static WalletTransactionDto ToDto(WalletTransaction t) => new(
        t.Id,
        t.Currency,
        t.Amount,
        t.BalanceAfter,
        t.Reason,
        t.ReferenceId,
        t.Note,
        t.CreatedAt);
}
