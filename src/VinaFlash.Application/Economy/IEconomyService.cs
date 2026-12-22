using FluentValidation;
using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Economy;

public interface IEconomyService
{
    Task<WalletDto> GetWalletAsync(Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<WalletTransactionDto>> GetRecentTransactionsAsync(
        Guid userId,
        int limit = 30,
        CancellationToken ct = default);

    Task<IReadOnlyList<ShopItemDto>> GetShopCatalogAsync(Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<InventoryItemDto>> GetInventoryAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Cộng tiền vào ví (idempotent theo IdempotencyKey, tự áp trần xu/ngày nếu enforceDailyCoinCap = true).
    /// </summary>
    Task<Result<WalletTransactionDto>> CreditAsync(
        Guid userId,
        CurrencyType currency,
        int amount,
        WalletTransactionReason reason,
        string idempotencyKey,
        string? referenceId = null,
        string? note = null,
        bool enforceDailyCoinCap = true,
        CancellationToken ct = default);

    /// <summary>
    /// Trừ tiền khỏi ví (kiểm tra số dư không âm, idempotent theo IdempotencyKey, chạy trong transaction).
    /// </summary>
    Task<Result<WalletTransactionDto>> DebitAsync(
        Guid userId,
        CurrencyType currency,
        int amount,
        WalletTransactionReason reason,
        string idempotencyKey,
        string? referenceId = null,
        string? note = null,
        CancellationToken ct = default);

    /// <summary>
    /// Mua vật phẩm từ Shop trong 1 transaction: kiểm tra hạn bán, giới hạn mua/tồn kho, trừ ví, cộng túi đồ.
    /// </summary>
    Task<Result<PurchaseShopItemResponse>> PurchaseShopItemAsync(
        Guid userId,
        PurchaseShopItemRequest request,
        CancellationToken ct = default);

    /// <summary>
    /// Tiêu thụ 1 Khiên bảo vệ chuỗi (Streak Freeze) trong túi đồ nếu có. Trả về true nếu đã trừ thành công.
    /// </summary>
    Task<bool> TryConsumeStreakFreezeAsync(Guid userId, CancellationToken ct = default);

    Task<int> GetStreakFreezeCountAsync(Guid userId, CancellationToken ct = default);

    Task<EconomyFormulaSettings> GetFormulaSettingsAsync(CancellationToken ct = default);
}

public sealed class PurchaseShopItemRequestValidator : AbstractValidator<PurchaseShopItemRequest>
{
    public PurchaseShopItemRequestValidator()
    {
        RuleFor(x => x.ShopItemId)
            .NotEmpty()
            .WithMessage("Vui lòng chọn vật phẩm hợp lệ.");

        RuleFor(x => x.Quantity)
            .InclusiveBetween(1, 20)
            .WithMessage("Số lượng mua phải từ 1 đến 20.");

        RuleFor(x => x.IdempotencyKey)
            .NotEmpty()
            .WithMessage("Thiếu mã giao dịch chống trùng lặp (IdempotencyKey).");
    }
}
