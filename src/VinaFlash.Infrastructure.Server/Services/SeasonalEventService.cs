using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Events;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class SeasonalEventService : ISeasonalEventService
{
    private readonly AppDbContext _db;
    private readonly IEconomyService _economyService;
    private readonly IDateTimeProvider _clock;

    public SeasonalEventService(
        AppDbContext db,
        IEconomyService economyService,
        IDateTimeProvider clock)
    {
        _db = db;
        _economyService = economyService;
        _clock = clock;
    }

    public async Task<ActiveEventsOverviewDto> GetActiveEventsAsync(Guid currentUserId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var allCandidates = await _db.SeasonalEvents
            .AsNoTracking()
            .Where(e => !e.IsEmergencyDisabled &&
                        (e.Status == SeasonalEventStatus.Active || e.Status == SeasonalEventStatus.Scheduled))
            .ToListAsync(ct);

        var active = allCandidates
            .Where(e => SeasonalEventPolicy.IsEventActiveAt(e.StartsAtUtc, e.EndsAtUtc, e.Status, e.IsEmergencyDisabled, now))
            .OrderByDescending(e => e.Priority)
            .ThenByDescending(e => e.StartsAtUtc)
            .ToList();

        if (active.Count == 0)
        {
            return new ActiveEventsOverviewDto(SeasonalThemeConfigDto.OfflineFallback, Array.Empty<SeasonalEventSummaryDto>());
        }

        var eventIds = active.Select(e => e.Id).ToList();
        var progresses = await _db.UserEventProgresses
            .AsNoTracking()
            .Where(p => p.UserId == currentUserId && eventIds.Contains(p.SeasonalEventId))
            .ToDictionaryAsync(p => p.SeasonalEventId, ct);

        var summaries = active.Select(e =>
        {
            progresses.TryGetValue(e.Id, out var prog);
            return ToSummaryDto(e, prog);
        }).ToList();

        var primary = SeasonalEventPolicy.SelectPrimaryThemeEvent(summaries);
        return new ActiveEventsOverviewDto(
            PrimaryTheme: primary?.Theme ?? SeasonalThemeConfigDto.OfflineFallback,
            ActiveEvents: summaries);
    }

    public async Task<Result<SeasonalEventDetailDto>> GetEventDetailAsync(
        Guid currentUserId,
        Guid eventId,
        CancellationToken ct = default)
    {
        var ev = await _db.SeasonalEvents
            .AsNoTracking()
            .Include(e => e.Tasks)
            .Include(e => e.RewardTiers)
            .Include(e => e.ShopItems)
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);

        if (ev is null || !SeasonalEventPolicy.IsEventActiveAt(ev.StartsAtUtc, ev.EndsAtUtc, ev.Status, ev.IsEmergencyDisabled, _clock.UtcNow))
        {
            return Result<SeasonalEventDetailDto>.Failure("EVENT_NOT_ACTIVE", "Sự kiện này đã kết thúc hoặc tạm ngừng.");
        }

        var prog = await _db.UserEventProgresses
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == currentUserId && p.SeasonalEventId == eventId, ct);

        var claimedTasks = ParseStringSet(prog?.ClaimedTaskCodesJson);
        var claimedTiers = ParseIntSet(prog?.ClaimedTierOrdersJson);
        var purchasedCounts = ParseStringIntDict(prog?.PurchasedShopCountsJson);
        int earnedTotal = prog?.EarnedCurrencyTotal ?? 0;
        int currentBalance = prog?.CurrentCurrencyBalance ?? 0;

        var tasks = ev.Tasks
            .OrderBy(t => t.SortOrder)
            .Select(t =>
            {
                int currentVal = GetTaskProgressValue(t.RuleType, prog);
                bool completed = currentVal >= t.TargetValue;
                bool claimed = claimedTasks.Contains(t.Code);
                return new EventTaskDto(
                    t.Id, t.Code, t.Title, t.Description, t.RuleType,
                    Math.Min(currentVal, t.TargetValue), t.TargetValue, t.CurrencyReward,
                    completed, claimed);
            }).ToList();

        var tiers = ev.RewardTiers
            .OrderBy(t => t.TierOrder)
            .Select(t => new EventRewardTierDto(
                t.Id, t.TierOrder, t.RequiredCurrency, t.Title,
                t.RewardKind, t.RewardAmount, t.RewardItemCode,
                IsUnlocked: earnedTotal >= t.RequiredCurrency,
                IsClaimed: claimedTiers.Contains(t.TierOrder)))
            .ToList();

        var shopItems = ev.ShopItems
            .OrderBy(i => i.SortOrder)
            .Select(i =>
            {
                int bought = purchasedCounts.GetValueOrDefault(i.Code, 0);
                bool withinLimit = !i.MaxPurchasesPerUser.HasValue || bought < i.MaxPurchasesPerUser.Value;
                bool canBuy = withinLimit && currentBalance >= i.CostEventCurrency;
                return new EventShopItemDto(
                    i.Id, i.Code, i.Name, i.Description, i.CostEventCurrency,
                    i.MaxPurchasesPerUser, bought, canBuy,
                    i.RewardKind, i.RewardAmount, i.RewardItemCode);
            }).ToList();

        return Result<SeasonalEventDetailDto>.Success(new SeasonalEventDetailDto(
            Summary: ToSummaryDto(ev, prog),
            Tasks: tasks,
            RewardTiers: tiers,
            ShopItems: shopItems));
    }

    public async Task<Result<ClaimEventRewardResponseDto>> ClaimTaskAsync(
        Guid currentUserId,
        Guid eventId,
        Guid taskId,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var ev = await _db.SeasonalEvents
            .AsNoTracking()
            .Include(e => e.Tasks)
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);

        if (ev is null || !SeasonalEventPolicy.IsEventActiveAt(ev.StartsAtUtc, ev.EndsAtUtc, ev.Status, ev.IsEmergencyDisabled, now))
        {
            return Result<ClaimEventRewardResponseDto>.Failure("EVENT_NOT_ACTIVE", "Sự kiện đã hết hạn hoặc tạm đóng — không thể nhận thưởng.");
        }

        var task = ev.Tasks.FirstOrDefault(t => t.Id == taskId);
        if (task is null)
        {
            return Result<ClaimEventRewardResponseDto>.Failure("TASK_NOT_FOUND", "Không tìm thấy nhiệm vụ sự kiện.");
        }

        var prog = await GetOrCreateProgressAsync(currentUserId, eventId, now, ct);
        var claimedTasks = ParseStringSet(prog.ClaimedTaskCodesJson);

        if (claimedTasks.Contains(task.Code))
        {
            var w0 = await _economyService.GetWalletAsync(currentUserId, ct);
            return Result<ClaimEventRewardResponseDto>.Success(new ClaimEventRewardResponseDto(
                IsAlreadyClaimed: true, task.Title, 0, 0, 0, null, prog.CurrentCurrencyBalance, w0));
        }

        int currentVal = GetTaskProgressValue(task.RuleType, prog);
        if (currentVal < task.TargetValue)
        {
            return Result<ClaimEventRewardResponseDto>.Failure("TASK_NOT_COMPLETED", "Bạn chưa hoàn thành nhiệm vụ sự kiện này.");
        }

        claimedTasks.Add(task.Code);
        prog.ClaimedTaskCodesJson = JsonSerializer.Serialize(claimedTasks);
        prog.EarnedCurrencyTotal += task.CurrencyReward;
        prog.CurrentCurrencyBalance += task.CurrencyReward;
        prog.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);

        var wallet = await _economyService.GetWalletAsync(currentUserId, ct);
        return Result<ClaimEventRewardResponseDto>.Success(new ClaimEventRewardResponseDto(
            IsAlreadyClaimed: false,
            Title: task.Title,
            EventCurrencyAwarded: task.CurrencyReward,
            CoinsAwarded: 0,
            GemsAwarded: 0,
            ItemCodeAwarded: null,
            NewEventCurrencyBalance: prog.CurrentCurrencyBalance,
            Wallet: wallet));
    }

    public async Task<Result<ClaimEventRewardResponseDto>> ClaimTierAsync(
        Guid currentUserId,
        Guid eventId,
        int tierOrder,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var ev = await _db.SeasonalEvents
            .AsNoTracking()
            .Include(e => e.RewardTiers)
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);

        if (ev is null || !SeasonalEventPolicy.IsEventActiveAt(ev.StartsAtUtc, ev.EndsAtUtc, ev.Status, ev.IsEmergencyDisabled, now))
        {
            return Result<ClaimEventRewardResponseDto>.Failure("EVENT_NOT_ACTIVE", "Sự kiện đã hết hạn hoặc tạm đóng — không thể nhận thưởng mốc.");
        }

        var tier = ev.RewardTiers.FirstOrDefault(t => t.TierOrder == tierOrder);
        if (tier is null)
        {
            return Result<ClaimEventRewardResponseDto>.Failure("TIER_NOT_FOUND", "Không tìm thấy mốc thưởng sự kiện.");
        }

        var prog = await GetOrCreateProgressAsync(currentUserId, eventId, now, ct);
        var claimedTiers = ParseIntSet(prog.ClaimedTierOrdersJson);

        if (claimedTiers.Contains(tierOrder))
        {
            var w0 = await _economyService.GetWalletAsync(currentUserId, ct);
            return Result<ClaimEventRewardResponseDto>.Success(new ClaimEventRewardResponseDto(
                IsAlreadyClaimed: true, tier.Title, 0, 0, 0, null, prog.CurrentCurrencyBalance, w0));
        }

        if (prog.EarnedCurrencyTotal < tier.RequiredCurrency)
        {
            return Result<ClaimEventRewardResponseDto>.Failure("TIER_LOCKED", $"Cần tích lũy đủ {tier.RequiredCurrency} {ev.CurrencyName} để mở khóa mốc này.");
        }

        string idempKey = $"evtier:{eventId:N}:{currentUserId:N}:t{tierOrder}";
        var (coins, gems, itemCode) = await GrantEventRewardAsync(
            currentUserId, tier.RewardKind, tier.RewardAmount, tier.RewardItemCode,
            idempKey, ev.Code, $"Thưởng sự kiện {ev.Name} - {tier.Title}", now, ct);

        claimedTiers.Add(tierOrder);
        prog.ClaimedTierOrdersJson = JsonSerializer.Serialize(claimedTiers);
        prog.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);

        var wallet = await _economyService.GetWalletAsync(currentUserId, ct);
        return Result<ClaimEventRewardResponseDto>.Success(new ClaimEventRewardResponseDto(
            IsAlreadyClaimed: false, tier.Title, 0, coins, gems, itemCode, prog.CurrentCurrencyBalance, wallet));
    }

    public async Task<Result<PurchaseEventShopItemResponseDto>> PurchaseEventShopItemAsync(
        Guid currentUserId,
        Guid eventId,
        PurchaseEventShopItemRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return Result<PurchaseEventShopItemResponseDto>.Failure("MISSING_IDEMPOTENCY_KEY", "Thiếu IdempotencyKey.");
        }

        var now = _clock.UtcNow;
        var ev = await _db.SeasonalEvents
            .AsNoTracking()
            .Include(e => e.ShopItems)
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);

        if (ev is null || !SeasonalEventPolicy.IsEventActiveAt(ev.StartsAtUtc, ev.EndsAtUtc, ev.Status, ev.IsEmergencyDisabled, now))
        {
            return Result<PurchaseEventShopItemResponseDto>.Failure("EVENT_NOT_ACTIVE", "Cửa hàng sự kiện đã đóng vì sự kiện hết hạn hoặc tạm ngừng.");
        }

        var item = ev.ShopItems.FirstOrDefault(i => i.Id == request.EventShopItemId);
        if (item is null)
        {
            return Result<PurchaseEventShopItemResponseDto>.Failure("ITEM_NOT_FOUND", "Không tìm thấy vật phẩm trong cửa hàng sự kiện.");
        }

        var prog = await GetOrCreateProgressAsync(currentUserId, eventId, now, ct);
        var purchased = ParseStringIntDict(prog.PurchasedShopCountsJson);
        int bought = purchased.GetValueOrDefault(item.Code, 0);

        if (item.MaxPurchasesPerUser.HasValue && bought >= item.MaxPurchasesPerUser.Value)
        {
            return Result<PurchaseEventShopItemResponseDto>.Failure("PURCHASE_LIMIT_REACHED", "Bạn đã đạt giới hạn đổi vật phẩm này trong sự kiện.");
        }

        if (prog.CurrentCurrencyBalance < item.CostEventCurrency)
        {
            return Result<PurchaseEventShopItemResponseDto>.Failure("INSUFFICIENT_EVENT_CURRENCY", $"Bạn chưa đủ {item.CostEventCurrency} {ev.CurrencyName} để đổi.");
        }

        prog.CurrentCurrencyBalance -= item.CostEventCurrency;
        purchased[item.Code] = bought + 1;
        prog.PurchasedShopCountsJson = JsonSerializer.Serialize(purchased);
        prog.MarkUpdated(now);

        string idempKey = $"evshop:{eventId:N}:{request.IdempotencyKey.Trim()}";
        var (coins, gems, itemCode) = await GrantEventRewardAsync(
            currentUserId, item.RewardKind, item.RewardAmount, item.RewardItemCode,
            idempKey, item.Code, $"Đổi quà sự kiện {ev.Name}: {item.Name}", now, ct);

        await _db.SaveChangesAsync(ct);

        var wallet = await _economyService.GetWalletAsync(currentUserId, ct);
        return Result<PurchaseEventShopItemResponseDto>.Success(new PurchaseEventShopItemResponseDto(
            IsAlreadyProcessed: false,
            ItemName: item.Name,
            NewEventCurrencyBalance: prog.CurrentCurrencyBalance,
            CoinsAwarded: coins,
            GemsAwarded: gems,
            ItemCodeAwarded: itemCode,
            Wallet: wallet));
    }

    public async Task RecordActivityForActiveEventsAsync(
        Guid userId,
        int lessonsDelta = 0,
        int xpDelta = 0,
        int perfectLessonsDelta = 0,
        int speakingDelta = 0,
        int practiceSessionsDelta = 0,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var candidates = await _db.SeasonalEvents
            .AsNoTracking()
            .Where(e => !e.IsEmergencyDisabled &&
                        (e.Status == SeasonalEventStatus.Active || e.Status == SeasonalEventStatus.Scheduled))
            .ToListAsync(ct);

        var activeIds = candidates
            .Where(e => SeasonalEventPolicy.IsEventActiveAt(e.StartsAtUtc, e.EndsAtUtc, e.Status, e.IsEmergencyDisabled, now))
            .Select(e => e.Id)
            .ToList();

        if (activeIds.Count == 0) return;

        var existing = await _db.UserEventProgresses
            .Where(p => p.UserId == userId && activeIds.Contains(p.SeasonalEventId))
            .ToDictionaryAsync(p => p.SeasonalEventId, ct);

        int dropBonus = Math.Max(0, lessonsDelta) * 5 + Math.Max(0, practiceSessionsDelta) * 3;

        foreach (var eventId in activeIds)
        {
            if (!existing.TryGetValue(eventId, out var prog))
            {
                prog = new UserEventProgress
                {
                    UserId = userId,
                    SeasonalEventId = eventId,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _db.UserEventProgresses.Add(prog);
            }

            prog.LessonsCompletedInEvent += Math.Max(0, lessonsDelta);
            prog.XpEarnedInEvent += Math.Max(0, xpDelta);
            prog.PerfectLessonsInEvent += Math.Max(0, perfectLessonsDelta);
            prog.SpeakingCompletedInEvent += Math.Max(0, speakingDelta);
            prog.PracticeSessionsInEvent += Math.Max(0, practiceSessionsDelta);

            if (dropBonus > 0)
            {
                prog.EarnedCurrencyTotal += dropBonus;
                prog.CurrentCurrencyBalance += dropBonus;
            }

            prog.MarkUpdated(now);
        }

        await _db.SaveChangesAsync(ct);
    }

    // ==================== ADMIN ====================

    public async Task<IReadOnlyList<SeasonalEventSummaryDto>> AdminListAllEventsAsync(CancellationToken ct = default)
    {
        var events = await _db.SeasonalEvents
            .AsNoTracking()
            .OrderByDescending(e => e.StartsAtUtc)
            .ToListAsync(ct);

        return events.Select(e => ToSummaryDto(e, null)).ToList();
    }

    public async Task<Result<SeasonalEventSummaryDto>> AdminUpsertEventAsync(
        Guid? eventId,
        AdminUpsertSeasonalEventRequest request,
        CancellationToken ct = default)
    {
        if (request.EndsAtUtc <= request.StartsAtUtc)
        {
            return Result<SeasonalEventSummaryDto>.Failure("INVALID_TIME_RANGE", "Thời gian kết thúc phải sau thời gian bắt đầu.");
        }

        var wcag = SeasonalEventPolicy.ValidateThemeWcagAA(
            request.AccentHexLight, request.AccentHexDark, request.SurfaceTintHexLight, request.SurfaceTintHexDark);
        if (!wcag.IsValid)
        {
            return Result<SeasonalEventSummaryDto>.Failure("THEME_WCAG_AA_FAILED", wcag.ErrorMessage!);
        }

        string normalizedCode = request.Code.Trim().ToLowerInvariant();
        bool duplicateCode = await _db.SeasonalEvents
            .AsNoTracking()
            .AnyAsync(e => e.Code == normalizedCode && (!eventId.HasValue || e.Id != eventId.Value), ct);
        if (duplicateCode)
        {
            return Result<SeasonalEventSummaryDto>.Failure("CODE_DUPLICATE", "Mã sự kiện đã tồn tại.");
        }

        var now = _clock.UtcNow;
        SeasonalEvent entity;
        if (eventId.HasValue)
        {
            entity = await _db.SeasonalEvents.FirstOrDefaultAsync(e => e.Id == eventId.Value, ct)
                ?? throw new KeyNotFoundException("Không tìm thấy sự kiện.");
        }
        else
        {
            entity = new SeasonalEvent { CreatedAt = now };
            _db.SeasonalEvents.Add(entity);
        }

        entity.Code = normalizedCode;
        entity.Name = request.Name.Trim();
        entity.Description = request.Description.Trim();
        entity.StartsAtUtc = DateTime.SpecifyKind(request.StartsAtUtc, DateTimeKind.Utc);
        entity.EndsAtUtc = DateTime.SpecifyKind(request.EndsAtUtc, DateTimeKind.Utc);
        entity.TimeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId) ? "Asia/Ho_Chi_Minh" : request.TimeZoneId.Trim();
        entity.Priority = request.Priority;
        entity.Status = request.Status;
        entity.CurrencyCode = request.CurrencyCode.Trim().ToLowerInvariant();
        entity.CurrencyName = request.CurrencyName.Trim();
        entity.CurrencyEmoji = string.IsNullOrWhiteSpace(request.CurrencyEmoji) ? "🎁" : request.CurrencyEmoji.Trim();
        entity.BannerTitle = request.BannerTitle.Trim();
        entity.BannerSubtitle = request.BannerSubtitle.Trim();
        entity.AccentHexLight = request.AccentHexLight.Trim();
        entity.AccentHexDark = request.AccentHexDark.Trim();
        entity.SurfaceTintHexLight = request.SurfaceTintHexLight.Trim();
        entity.SurfaceTintHexDark = request.SurfaceTintHexDark.Trim();
        entity.MascotHatKey = string.IsNullOrWhiteSpace(request.MascotHatKey) ? "none" : request.MascotHatKey.Trim();
        entity.SoundThemeKey = string.IsNullOrWhiteSpace(request.SoundThemeKey) ? "default" : request.SoundThemeKey.Trim();
        entity.MarkUpdated(now);

        await _db.SaveChangesAsync(ct);
        return Result<SeasonalEventSummaryDto>.Success(ToSummaryDto(entity, null));
    }

    public async Task<Result<bool>> AdminSetEmergencyDisableAsync(Guid eventId, bool disabled, CancellationToken ct = default)
    {
        var ev = await _db.SeasonalEvents.FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (ev is null)
        {
            return Result<bool>.Failure("EVENT_NOT_FOUND", "Không tìm thấy sự kiện.");
        }

        ev.IsEmergencyDisabled = disabled;
        ev.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        return Result<bool>.Success(disabled);
    }

    private async Task<(int Coins, int Gems, string? ItemCode)> GrantEventRewardAsync(
        Guid userId,
        EventRewardKind kind,
        int amount,
        string? itemCode,
        string idempotencyKey,
        string referenceId,
        string note,
        DateTime now,
        CancellationToken ct)
    {
        if (kind == EventRewardKind.Coins && amount > 0)
        {
            var res = await _economyService.CreditAsync(
                userId, CurrencyType.Coin, amount, WalletTransactionReason.EventReward,
                idempotencyKey, referenceId, note, enforceDailyCoinCap: false, ct);
            return (res.IsSuccess && res.Value is not null ? res.Value.Amount : 0, 0, null);
        }

        if (kind == EventRewardKind.Gems && amount > 0)
        {
            var res = await _economyService.CreditAsync(
                userId, CurrencyType.Gem, amount, WalletTransactionReason.EventReward,
                idempotencyKey, referenceId, note, enforceDailyCoinCap: false, ct);
            return (0, res.IsSuccess && res.Value is not null ? res.Value.Amount : 0, null);
        }

        if (!string.IsNullOrWhiteSpace(itemCode))
        {
            var shopItem = await _db.ShopItems.AsNoTracking().FirstOrDefaultAsync(i => i.Code == itemCode, ct);
            if (shopItem is not null)
            {
                var inv = await _db.UserInventoryItems
                    .FirstOrDefaultAsync(u => u.UserId == userId && u.ShopItemId == shopItem.Id, ct);
                if (inv is null)
                {
                    _db.UserInventoryItems.Add(new UserInventoryItem
                    {
                        UserId = userId,
                        ShopItemId = shopItem.Id,
                        Quantity = Math.Max(1, amount),
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }
                else
                {
                    inv.Quantity += Math.Max(1, amount);
                    inv.MarkUpdated(now);
                }
            }
            return (0, 0, itemCode);
        }

        return (0, 0, null);
    }

    private async Task<UserEventProgress> GetOrCreateProgressAsync(Guid userId, Guid eventId, DateTime now, CancellationToken ct)
    {
        var prog = await _db.UserEventProgresses
            .FirstOrDefaultAsync(p => p.UserId == userId && p.SeasonalEventId == eventId, ct);
        if (prog is not null) return prog;

        prog = new UserEventProgress
        {
            UserId = userId,
            SeasonalEventId = eventId,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.UserEventProgresses.Add(prog);
        await _db.SaveChangesAsync(ct);
        return prog;
    }

    private static int GetTaskProgressValue(EventTaskRuleType rule, UserEventProgress? prog) => prog is null ? 0 : rule switch
    {
        EventTaskRuleType.LessonsCompleted => prog.LessonsCompletedInEvent,
        EventTaskRuleType.XpEarned => prog.XpEarnedInEvent,
        EventTaskRuleType.PerfectLessons => prog.PerfectLessonsInEvent,
        EventTaskRuleType.SpeakingCompleted => prog.SpeakingCompletedInEvent,
        EventTaskRuleType.PracticeSessions => prog.PracticeSessionsInEvent,
        _ => 0
    };

    private static SeasonalEventSummaryDto ToSummaryDto(SeasonalEvent e, UserEventProgress? prog) => new(
        EventId: e.Id,
        Code: e.Code,
        Name: e.Name,
        Description: e.Description,
        StartsAtUtc: e.StartsAtUtc,
        EndsAtUtc: e.EndsAtUtc,
        TimeZoneId: e.TimeZoneId,
        Priority: e.Priority,
        Status: e.Status,
        IsEmergencyDisabled: e.IsEmergencyDisabled,
        CurrencyCode: e.CurrencyCode,
        CurrencyName: e.CurrencyName,
        CurrencyEmoji: e.CurrencyEmoji,
        EarnedCurrencyTotal: prog?.EarnedCurrencyTotal ?? 0,
        CurrentCurrencyBalance: prog?.CurrentCurrencyBalance ?? 0,
        Theme: new SeasonalThemeConfigDto(
            e.Code, e.BannerTitle, e.BannerSubtitle,
            e.AccentHexLight, e.AccentHexDark, e.SurfaceTintHexLight, e.SurfaceTintHexDark,
            e.MascotHatKey, e.SoundThemeKey));

    private static HashSet<string> ParseStringSet(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new(StringComparer.OrdinalIgnoreCase);
        try { return (JsonSerializer.Deserialize<List<string>>(json) ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase); }
        catch { return new(StringComparer.OrdinalIgnoreCase); }
    }

    private static HashSet<int> ParseIntSet(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try { return (JsonSerializer.Deserialize<List<int>>(json) ?? []).ToHashSet(); }
        catch { return new(); }
    }

    private static Dictionary<string, int> ParseStringIntDict(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new(StringComparer.OrdinalIgnoreCase);
        try { return new Dictionary<string, int>(JsonSerializer.Deserialize<Dictionary<string, int>>(json) ?? [], StringComparer.OrdinalIgnoreCase); }
        catch { return new(StringComparer.OrdinalIgnoreCase); }
    }
}
