using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Economy;

public sealed record WalletDto(
    int Coins,
    int Gems,
    int CoinsEarnedToday,
    int DailyCoinEarnCap,
    int StreakFreezeCount,
    DateTime UpdatedAtUtc);

public sealed record WalletTransactionDto(
    Guid Id,
    CurrencyType Currency,
    int Amount,
    int BalanceAfter,
    WalletTransactionReason Reason,
    string? ReferenceId,
    string? Note,
    DateTime CreatedAtUtc);

public sealed record ShopItemDto(
    Guid Id,
    string Code,
    string Name,
    string Description,
    ShopItemCategory Category,
    CurrencyType Currency,
    int Price,
    int? MaxPerUser,
    int? MaxOwnedQuantity,
    int? DurationMinutes,
    string IconKey,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    int OwnedQuantity,
    int PurchasedCount,
    bool CanPurchase,
    string? UnavailableReason);

public sealed record InventoryItemDto(
    Guid ShopItemId,
    string Code,
    string Name,
    ShopItemCategory Category,
    string IconKey,
    int Quantity,
    DateTime? ExpiresAtUtc);

/// <summary>
/// Yêu cầu mua vật phẩm từ Shop. Bắt buộc có IdempotencyKey do client sinh để chống trừ tiền 2 lần khi mạng chập chờn.
/// </summary>
public sealed record PurchaseShopItemRequest(
    Guid ShopItemId,
    int Quantity,
    Guid IdempotencyKey);

public sealed record PurchaseShopItemResponse(
    Guid TransactionId,
    bool IsDuplicate,
    ShopItemDto Item,
    int QuantityPurchased,
    int TotalPricePaid,
    CurrencyType Currency,
    WalletDto Wallet);
