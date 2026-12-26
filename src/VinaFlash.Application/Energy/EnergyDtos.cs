using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Energy;

/// <summary>Vì sao đang học không giới hạn.</summary>
public enum UnlimitedReason { None = 0, Newcomer = 1, Welcome = 2, Plan = 3 }

/// <summary>Mọi thứ app cần để vẽ bình và tự tính khi mất mạng.</summary>
public sealed record EnergyDto(
    bool Enabled,
    int Balance,
    int Max,
    int LessonCost,
    UnlimitedReason Unlimited,
    DateTime? UnlimitedUntilUtc,
    DateTime NextRefillAtUtc,
    DateOnly RefilledOn,
    int PracticeReward,
    int PracticeRewardsLeft,
    int RefillCoins,
    int RefillGems,
    int RefillsLeft,
    EnergyRules Rules,
    IReadOnlyList<Guid> OpenLessonIds,
    DateTime ServerUtc)
{
    public bool IsUnlimited => Unlimited != UnlimitedReason.None;
}

/// <param name="Key">Mã do app sinh cho lượt này; gửi lại bao nhiêu lần cũng chỉ tính một lần.</param>
public sealed record StartLessonRequest(Guid Key, Guid LessonId);

/// <param name="Allowed">Sai nghĩa là chưa đủ năng lượng và chưa trừ gì.</param>
public sealed record StartLessonResult(bool Allowed, int Charged, EnergyDto Energy);

public sealed record RefundLessonRequest(Guid LessonId);

public sealed record BuyEnergyRequest(CurrencyType Currency, Guid IdempotencyKey);

public enum OfflineEnergyKind { Lesson = 0, Practice = 1, RanOut = 2 }

/// <summary>Một việc xảy ra lúc mất mạng.</summary>
public sealed record OfflineEnergyEntry(Guid Key, OfflineEnergyKind Kind, Guid? LessonId, DateTime AtUtc);

public sealed record SyncEnergyRequest(IReadOnlyList<OfflineEnergyEntry> Entries)
{
    public const int MaxEntries = 200;
}

public interface IEnergyService
{
    Task<EnergyDto> GetAsync(Guid userId, CancellationToken ct = default);
    Task<Result<StartLessonResult>> StartLessonAsync(Guid userId, StartLessonRequest request, CancellationToken ct = default);
    Task<EnergyDto> RefundLessonAsync(Guid userId, Guid lessonId, CancellationToken ct = default);
    Task<Result<EnergyDto>> BuyAsync(Guid userId, BuyEnergyRequest request, CancellationToken ct = default);
    Task<EnergyDto> SyncAsync(Guid userId, IReadOnlyList<OfflineEnergyEntry> entries, CancellationToken ct = default);

    /// <summary>Thưởng một lượt ôn. Trả về số thật sự được cộng, 0 khi đã hết lượt hôm nay.</summary>
    Task<int> RewardPracticeAsync(Guid userId, Guid sessionId, CancellationToken ct = default);

    /// <summary>Quà đúng liên tiếp của một lượt học đã nộp.</summary>
    Task<int> RewardComboAsync(Guid userId, Guid attemptId, Guid lessonId, int claimed, int correctCount, CancellationToken ct = default);
    Task<EnergyDto> GrantAsync(Guid userId, int amount, string idempotencyKey, string note, CancellationToken ct = default);
    Task<EnergyRules> GetRulesAsync(CancellationToken ct = default);
}
