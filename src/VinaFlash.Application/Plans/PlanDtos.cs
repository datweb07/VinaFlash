using VinaFlash.Application.Common;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Plans;

public sealed record PlanProductDto(Guid Id, PlanTier Tier, string Name, int DurationDays, int PriceVnd, int PerMonthVnd);

/// <summary>Nâng từ Pro lên Max: app hiện rõ trước khi trả tiền.</summary>
public sealed record PlanQuoteDto(PlanTier Tier, DateTime StartsAtUtc, DateTime EndsAtUtc, int ConvertedFromDays, int ConvertedToDays);

public sealed record PlanCatalogDto(
    bool Enabled,
    bool AgeRestricted,
    bool TrialAvailable,
    int TrialDays,
    int AiTurnsPerDay,
    Entitlements Mine,
    IReadOnlyList<PlanProductDto> Products);

/// <param name="Repairable">Chuỗi sẽ có lại nếu sửa bây giờ, 0 là không có gì để sửa.</param>
public sealed record StreakRepairDto(int Streak, int RepairsLeft, int Repairable = 0);

public interface IEntitlementService
{
    Task<Entitlements> GetAsync(Guid userId, CancellationToken ct = default);
    Task<PlanRules> GetRulesAsync(CancellationToken ct = default);
}

public interface IPlanService
{
    /// <summary>Gói này lúc này có được bán không. Max chỉ bán khi AI đang chạy thật.</summary>
    Task<bool> IsSellableAsync(PlanTier tier, CancellationToken ct = default);
    /// <summary>Người này có dùng được quyền lợi của gói không, xét theo tuổi.</summary>
    Task<bool> IsForAsync(Guid userId, PlanTier tier, CancellationToken ct = default);
    Task<PlanCatalogDto> GetCatalogAsync(Guid userId, bool isAdmin, CancellationToken ct = default);
    Task<Result<PlanQuoteDto>> QuoteAsync(Guid userId, Guid productId, CancellationToken ct = default);
    Task<Result<Entitlements>> StartTrialAsync(Guid userId, CancellationToken ct = default);
    Task<StreakRepairDto> GetRepairAsync(Guid userId, CancellationToken ct = default);
    Task<Result<StreakRepairDto>> RepairStreakAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Gọi trong giao dịch của đơn hàng, chỉ thêm vào ngữ cảnh chứ không tự lưu.</summary>
    Task ApplyOrderAsync(PaymentOrder order, DateTime now, CancellationToken ct = default);

    /// <summary>Thu hồi phần chưa dùng của một đơn, trả về tỉ lệ chưa dùng. Cũng không tự lưu.</summary>
    Task<double> RevokeOrderAsync(PaymentOrder order, DateTime now, CancellationToken ct = default);
    Task<Result<Entitlements>> GrantAsync(Guid userId, PlanTier tier, int days, string idempotencyKey, string note, CancellationToken ct = default);
    Task<Result<int>> RevokeAllAsync(Guid userId, string note, CancellationToken ct = default);
    Task<int> SendExpiryRemindersAsync(CancellationToken ct = default);
}
