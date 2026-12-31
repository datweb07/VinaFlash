using VinaFlash.Application.Notifications;
using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Events;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Common;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class SeasonalEventService : ISeasonalEventService
{
    private readonly AppDbContext _db;
    private readonly IEconomyService _economyService;
    private readonly IDateTimeProvider _clock;

    private readonly INotificationService _notifications;

    public SeasonalEventService(
        AppDbContext db,
        IEconomyService economyService,
        IDateTimeProvider clock,
        INotificationService notifications)
    {
        _notifications = notifications;
        _db = db;
        _economyService = economyService;
        _clock = clock;
    }

    // Một người dùng chỉ xử lý một thao tác nhận thưởng tại một thời điểm trên mỗi máy chủ;
    // giữa nhiều máy chủ thì chỉ mục duy nhất của event_claims và cột Version chặn trùng.
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> UserLocks = new();

    public async Task<ActiveEventsOverviewDto> GetActiveEventsAsync(Guid currentUserId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        await GrantLeftoversAsync(currentUserId, now, ct);

        var candidates = await _db.SeasonalEvents
            .AsNoTracking()
            .Include(e => e.Tasks)
            .Include(e => e.RewardTiers)
            .Include(e => e.ShopItems)
            .Include(e => e.DailyGifts)
            .AsSplitQuery()
            .Where(e => !e.IsEmergencyDisabled && e.Status != SeasonalEventStatus.Draft)
            .ToListAsync(ct);

        // Gồm cả sự kiện vừa hết hạn còn trong 72 giờ nhận thưởng
        var shown = candidates
            .Where(e => SeasonalEventPolicy.CanStillClaim(e.StartsAtUtc, e.EndsAtUtc, e.Status, e.IsEmergencyDisabled, now))
            .OrderByDescending(e => e.EndsAtUtc > now)
            .ThenByDescending(e => e.Priority)
            .ThenByDescending(e => e.StartsAtUtc)
            .ToList();

        if (shown.Count == 0)
        {
            return new ActiveEventsOverviewDto(SeasonalThemeConfigDto.OfflineFallback, Array.Empty<SeasonalEventSummaryDto>(), []);
        }

        foreach (var ev in shown.Where(e => e.StartsAtUtc <= now && e.EndsAtUtc > now))
        {
            await _notifications.TryDispatchAsync(new NotificationDispatchRequest(
                currentUserId, NotificationCategory.SeasonalEvent, ev.Name,
                DedupeKey: $"event-start:{ev.Id:N}", InboxOnly: true), ct);
        }

        var details = new List<SeasonalEventDetailDto>();
        foreach (var ev in shown)
        {
            details.Add(await BuildDetailAsync(currentUserId, ev, now, ct));
        }

        var summaries = details.Select(d => d.Summary).ToList();
        var primary = SeasonalEventPolicy.SelectPrimaryThemeEvent(summaries.Where(e => e.EndsAtUtc > now));
        return new ActiveEventsOverviewDto(primary?.Theme ?? SeasonalThemeConfigDto.OfflineFallback, summaries, details);
    }

    public async Task<Result<SeasonalEventDetailDto>> GetEventDetailAsync(
        Guid currentUserId, Guid eventId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var ev = await LoadFullAsync(eventId, tracked: false, ct);
        if (ev is null || !SeasonalEventPolicy.CanStillClaim(ev.StartsAtUtc, ev.EndsAtUtc, ev.Status, ev.IsEmergencyDisabled, now))
        {
            return Result<SeasonalEventDetailDto>.Failure("EVENT_NOT_ACTIVE", "Sự kiện này đã kết thúc hoặc tạm ngừng.");
        }

        return Result<SeasonalEventDetailDto>.Success(await BuildDetailAsync(currentUserId, ev, now, ct));
    }

    private Task<SeasonalEvent?> LoadFullAsync(Guid eventId, bool tracked, CancellationToken ct)
    {
        IQueryable<SeasonalEvent> query = _db.SeasonalEvents
            .Include(e => e.Tasks)
            .Include(e => e.RewardTiers)
            .Include(e => e.ShopItems)
            .Include(e => e.DailyGifts)
            .AsSplitQuery();
        if (!tracked) query = query.AsNoTracking();
        return query.FirstOrDefaultAsync(e => e.Id == eventId, ct);
    }

    private async Task<SeasonalEventDetailDto> BuildDetailAsync(Guid userId, SeasonalEvent ev, DateTime now, CancellationToken ct)
    {
        var prog = await _db.UserEventProgresses
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId && p.SeasonalEventId == ev.Id, ct);

        var claimedTasks = ParseStringSet(prog?.ClaimedTaskCodesJson);
        var claimedTiers = ParseIntSet(prog?.ClaimedTierOrdersJson);
        var purchasedCounts = ParseStringIntDict(prog?.PurchasedShopCountsJson);
        int earnedTotal = prog?.EarnedCurrencyTotal ?? 0;
        int balance = prog?.CurrentCurrencyBalance ?? 0;
        bool running = ev.EndsAtUtc > now;

        var tasks = ev.Tasks
            .OrderBy(t => t.SortOrder)
            .Select(t =>
            {
                int current = GetTaskProgressValue(t.RuleType, prog);
                return new EventTaskDto(
                    t.Id, t.Code, t.Title, t.Description, t.RuleType,
                    Math.Min(current, t.TargetValue), t.TargetValue, t.CurrencyReward,
                    current >= t.TargetValue, claimedTasks.Contains(t.Code));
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
                return new EventShopItemDto(
                    i.Id, i.Code, i.Name, i.Description, i.CostEventCurrency,
                    i.MaxPurchasesPerUser, bought, withinLimit && balance >= i.CostEventCurrency,
                    i.RewardKind, i.RewardAmount, i.RewardItemCode);
            }).ToList();

        var (today, dayStart, dayEnd) = await TodayAsync(userId, now, ct);
        int lessonsToday = ev.DailyGifts.Count == 0 ? 0 : await LessonsBetweenAsync(userId, ev, dayStart, dayEnd, ct);
        var claimedToday = (await _db.EventClaims.AsNoTracking()
                .Where(c => c.UserId == userId && c.SeasonalEventId == ev.Id && c.Kind == "daily")
                .Select(c => c.RefKey)
                .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        var gifts = ev.DailyGifts
            .OrderBy(g => g.Step)
            .Select(g =>
            {
                bool claimed = claimedToday.Contains(DailyKey(today, g.Step));
                return new EventDailyGiftDto(g.Step, g.RequiredLessons, g.CurrencyReward, claimed,
                    running && !claimed && lessonsToday >= g.RequiredLessons);
            }).ToList();

        return new SeasonalEventDetailDto(
            ToSummaryDto(ev, prog), tasks, tiers, shopItems, gifts, lessonsToday, dayEnd,
            ev.EndsAtUtc + SeasonalEventPolicy.ClaimGrace);
    }

    private static string DailyKey(DateOnly day, int step) => $"{day:yyyyMMdd}:{step}";

    /// <summary>"Hôm nay" theo múi giờ của người học.</summary>
    private async Task<(DateOnly Day, DateTime StartUtc, DateTime EndUtc)> TodayAsync(Guid userId, DateTime now, CancellationToken ct)
    {
        string? zoneId = await _db.UserProfileStats.AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => s.TimeZoneId)
            .FirstOrDefaultAsync(ct);
        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(zoneId) ? "Asia/Ho_Chi_Minh" : zoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            zone = TimeZoneInfo.CreateCustomTimeZone("ICT", TimeSpan.FromHours(7), "Vietnam", "Vietnam");
        }

        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(now, DateTimeKind.Utc), zone);
        var midnight = DateTime.SpecifyKind(local.Date, DateTimeKind.Unspecified);
        return (DateOnly.FromDateTime(local),
            TimeZoneInfo.ConvertTimeToUtc(midnight, zone),
            TimeZoneInfo.ConvertTimeToUtc(midnight.AddDays(1), zone));
    }

    private Task<int> LessonsBetweenAsync(Guid userId, SeasonalEvent ev, DateTime from, DateTime to, CancellationToken ct)
    {
        var start = from > ev.StartsAtUtc ? from : ev.StartsAtUtc;
        var end = to < ev.EndsAtUtc ? to : ev.EndsAtUtc;
        return _db.LessonAttempts.AsNoTracking()
            .CountAsync(a => a.UserId == userId && a.IsPassed && a.CompletedAt >= start && a.CompletedAt < end, ct);
    }

    // ==================== NHẬN THƯỞNG ====================

    /// <summary>
    /// Mọi thao tác nhận và đổi đi qua đây: một giao dịch gồm trạng thái, phần thưởng và sổ nhận.
    /// Đã có trong sổ thì trả đúng kết quả cũ. Đụng khóa tương tranh thì làm lại, tối đa 3 lần.
    /// </summary>
    private async Task<Result<TResponse>> ClaimOnceAsync<TResponse>(
        Guid userId, Guid eventId, string kind, string refKey,
        Func<TResponse, TResponse> replay,
        Func<UserEventProgress, Task<Result<TResponse>>> apply,
        CancellationToken ct)
    {
        var gate = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            var strategy = _db.Database.CreateExecutionStrategy();
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return await strategy.ExecuteAsync(async () =>
                    {
                        _db.ChangeTracker.Clear();
                        await using var tx = await _db.Database.BeginTransactionAsync(ct);

                        string? previous = await _db.EventClaims.AsNoTracking()
                            .Where(c => c.UserId == userId && c.SeasonalEventId == eventId && c.Kind == kind && c.RefKey == refKey)
                            .Select(c => c.ResponseJson)
                            .FirstOrDefaultAsync(ct);
                        if (previous is not null)
                        {
                            return Result<TResponse>.Success(replay(JsonSerializer.Deserialize<TResponse>(previous)!));
                        }

                        var now = _clock.UtcNow;
                        var progress = await GetOrCreateProgressAsync(userId, eventId, now, ct);
                        var result = await apply(progress);
                        if (!result.IsSuccess)
                        {
                            await tx.RollbackAsync(ct);
                            _db.ChangeTracker.Clear();
                            return result;
                        }

                        _db.EventClaims.Add(new EventClaim
                        {
                            UserId = userId,
                            SeasonalEventId = eventId,
                            Kind = kind,
                            RefKey = refKey,
                            ResponseJson = JsonSerializer.Serialize(result.Value),
                            CreatedAt = now,
                            UpdatedAt = now
                        });
                        progress.Version++;
                        progress.MarkUpdated(now);
                        await _db.SaveChangesAsync(ct);
                        await tx.CommitAsync(ct);
                        return result;
                    });
                }
                catch (DbUpdateException) when (attempt < 3)
                {
                    _db.ChangeTracker.Clear();
                }
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private Task<Result<ClaimEventRewardResponseDto>> ClaimRewardAsync(
        Guid userId, Guid eventId, string kind, string refKey,
        Func<UserEventProgress, Task<Result<ClaimEventRewardResponseDto>>> apply,
        CancellationToken ct) =>
        ClaimOnceAsync(userId, eventId, kind, refKey,
            previous => previous with { IsAlreadyClaimed = true }, apply, ct);

    private static Result<ClaimEventRewardResponseDto> Fail(string code, string message) =>
        Result<ClaimEventRewardResponseDto>.Failure(code, message);

    private async Task<Result<ClaimEventRewardResponseDto>> ClaimedAsync(
        Guid userId, string title, UserEventProgress progress, CancellationToken ct) =>
        Result<ClaimEventRewardResponseDto>.Success(new ClaimEventRewardResponseDto(
            true, title, 0, 0, 0, null, progress.CurrentCurrencyBalance, await _economyService.GetWalletAsync(userId, ct)));

    private async Task<Result<ClaimEventRewardResponseDto>> AddCurrencyAsync(
        Guid userId, string title, int amount, UserEventProgress progress, CancellationToken ct)
    {
        progress.EarnedCurrencyTotal += amount;
        progress.CurrentCurrencyBalance += amount;
        return Result<ClaimEventRewardResponseDto>.Success(new ClaimEventRewardResponseDto(
            false, title, amount, 0, 0, null, progress.CurrentCurrencyBalance,
            await _economyService.GetWalletAsync(userId, ct)));
    }

    public async Task<Result<ClaimEventRewardResponseDto>> ClaimTaskAsync(
        Guid currentUserId, Guid eventId, Guid taskId, CancellationToken ct = default)
    {
        var ev = await LoadFullAsync(eventId, tracked: false, ct);
        if (ev is null || !SeasonalEventPolicy.CanStillClaim(ev.StartsAtUtc, ev.EndsAtUtc, ev.Status, ev.IsEmergencyDisabled, _clock.UtcNow))
        {
            return Fail("EVENT_NOT_ACTIVE", "Sự kiện đã hết hạn hoặc tạm đóng - không thể nhận thưởng.");
        }

        var task = ev.Tasks.FirstOrDefault(t => t.Id == taskId);
        return task is null
            ? Fail("TASK_NOT_FOUND", "Không tìm thấy nhiệm vụ sự kiện.")
            : await ClaimTaskCoreAsync(currentUserId, ev, task, ct);
    }

    private Task<Result<ClaimEventRewardResponseDto>> ClaimTaskCoreAsync(
        Guid userId, SeasonalEvent ev, EventTask task, CancellationToken ct) =>
        ClaimRewardAsync(userId, ev.Id, "task", task.Code, async progress =>
        {
            var claimed = ParseStringSet(progress.ClaimedTaskCodesJson);
            if (claimed.Contains(task.Code)) return await ClaimedAsync(userId, task.Title, progress, ct);
            if (GetTaskProgressValue(task.RuleType, progress) < task.TargetValue)
            {
                return Fail("TASK_NOT_COMPLETED", "Bạn chưa hoàn thành nhiệm vụ sự kiện này.");
            }

            claimed.Add(task.Code);
            progress.ClaimedTaskCodesJson = JsonSerializer.Serialize(claimed);
            return await AddCurrencyAsync(userId, task.Title, task.CurrencyReward, progress, ct);
        }, ct);

    public async Task<Result<ClaimEventRewardResponseDto>> ClaimTierAsync(
        Guid currentUserId, Guid eventId, int tierOrder, CancellationToken ct = default)
    {
        var ev = await LoadFullAsync(eventId, tracked: false, ct);
        if (ev is null || !SeasonalEventPolicy.CanStillClaim(ev.StartsAtUtc, ev.EndsAtUtc, ev.Status, ev.IsEmergencyDisabled, _clock.UtcNow))
        {
            return Fail("EVENT_NOT_ACTIVE", "Sự kiện đã hết hạn hoặc tạm đóng - không thể nhận thưởng mốc.");
        }

        var tier = ev.RewardTiers.FirstOrDefault(t => t.TierOrder == tierOrder);
        return tier is null
            ? Fail("TIER_NOT_FOUND", "Không tìm thấy mốc thưởng sự kiện.")
            : await ClaimTierCoreAsync(currentUserId, ev, tier, ct);
    }

    private Task<Result<ClaimEventRewardResponseDto>> ClaimTierCoreAsync(
        Guid userId, SeasonalEvent ev, EventRewardTier tier, CancellationToken ct) =>
        ClaimRewardAsync(userId, ev.Id, "tier", tier.TierOrder.ToString(), async progress =>
        {
            var claimed = ParseIntSet(progress.ClaimedTierOrdersJson);
            if (claimed.Contains(tier.TierOrder)) return await ClaimedAsync(userId, tier.Title, progress, ct);
            if (progress.EarnedCurrencyTotal < tier.RequiredCurrency)
            {
                return Fail("TIER_LOCKED", $"Cần tích lũy đủ {tier.RequiredCurrency} {ev.CurrencyName} để mở khóa mốc này.");
            }

            var granted = await GrantEventRewardAsync(
                userId, tier.RewardKind, tier.RewardAmount, tier.RewardItemCode,
                $"evtier:{ev.Id:N}:{userId:N}:t{tier.TierOrder}", ev.Code, $"Thưởng sự kiện {ev.Name} - {tier.Title}", ct);
            if (!granted.IsSuccess) return Fail(granted.ErrorCode!, granted.ErrorMessage!);

            claimed.Add(tier.TierOrder);
            progress.ClaimedTierOrdersJson = JsonSerializer.Serialize(claimed);
            var (coins, gems, itemCode) = granted.Value;
            return Result<ClaimEventRewardResponseDto>.Success(new ClaimEventRewardResponseDto(
                false, tier.Title, 0, coins, gems, itemCode, progress.CurrentCurrencyBalance,
                await _economyService.GetWalletAsync(userId, ct)));
        }, ct);

    public async Task<Result<ClaimEventRewardResponseDto>> ClaimDailyGiftAsync(
        Guid currentUserId, Guid eventId, int step, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var ev = await LoadFullAsync(eventId, tracked: false, ct);
        if (ev is null || !SeasonalEventPolicy.IsEventActiveAt(ev.StartsAtUtc, ev.EndsAtUtc, ev.Status, ev.IsEmergencyDisabled, now))
        {
            return Fail("EVENT_NOT_ACTIVE", "Quà hằng ngày chỉ nhận được khi sự kiện đang diễn ra.");
        }

        var gift = ev.DailyGifts.FirstOrDefault(g => g.Step == step);
        if (gift is null) return Fail("GIFT_NOT_FOUND", "Không tìm thấy quà hằng ngày.");

        var (today, start, end) = await TodayAsync(currentUserId, now, ct);
        return await ClaimRewardAsync(currentUserId, eventId, "daily", DailyKey(today, step), async progress =>
        {
            int lessons = await LessonsBetweenAsync(currentUserId, ev, start, end, ct);
            return lessons < gift.RequiredLessons
                ? Fail("GIFT_LOCKED", $"Học đủ {gift.RequiredLessons} bài trong hôm nay để mở quà.")
                : await AddCurrencyAsync(currentUserId, $"Quà hôm nay {step}", gift.CurrencyReward, progress, ct);
        }, ct);
    }

    public async Task<Result<PurchaseEventShopItemResponseDto>> PurchaseEventShopItemAsync(
        Guid currentUserId, Guid eventId, PurchaseEventShopItemRequest request, CancellationToken ct = default)
    {
        static Result<PurchaseEventShopItemResponseDto> Reject(string code, string message) =>
            Result<PurchaseEventShopItemResponseDto>.Failure(code, message);

        string key = request.IdempotencyKey?.Trim() ?? string.Empty;
        if (key.Length is 0 or > 120) return Reject("MISSING_IDEMPOTENCY_KEY", "Thiếu IdempotencyKey.");

        var ev = await LoadFullAsync(eventId, tracked: false, ct);
        if (ev is null || !SeasonalEventPolicy.CanStillClaim(ev.StartsAtUtc, ev.EndsAtUtc, ev.Status, ev.IsEmergencyDisabled, _clock.UtcNow))
        {
            return Reject("EVENT_NOT_ACTIVE", "Cửa hàng sự kiện đã đóng vì sự kiện hết hạn hoặc tạm ngừng.");
        }

        var item = ev.ShopItems.FirstOrDefault(i => i.Id == request.EventShopItemId);
        if (item is null) return Reject("ITEM_NOT_FOUND", "Không tìm thấy vật phẩm trong cửa hàng sự kiện.");

        var result = await ClaimOnceAsync<PurchaseEventShopItemResponseDto>(currentUserId, eventId, "shop", key,
            previous => previous with { IsAlreadyProcessed = true },
            async progress =>
            {
                var purchased = ParseStringIntDict(progress.PurchasedShopCountsJson);
                int bought = purchased.GetValueOrDefault(item.Code, 0);
                if (item.MaxPurchasesPerUser is { } limit && bought >= limit)
                {
                    return Reject("PURCHASE_LIMIT_REACHED", "Bạn đã đạt giới hạn đổi vật phẩm này trong sự kiện.");
                }

                if (progress.CurrentCurrencyBalance < item.CostEventCurrency)
                {
                    return Reject("INSUFFICIENT_EVENT_CURRENCY", $"Bạn chưa đủ {item.CostEventCurrency} {ev.CurrencyName} để đổi.");
                }

                var granted = await GrantEventRewardAsync(
                    currentUserId, item.RewardKind, item.RewardAmount, item.RewardItemCode,
                    $"evshop:{eventId:N}:{currentUserId:N}:{key}", item.Code, $"Đổi quà sự kiện {ev.Name}: {item.Name}", ct);
                if (!granted.IsSuccess) return Reject(granted.ErrorCode!, granted.ErrorMessage!);

                progress.CurrentCurrencyBalance -= item.CostEventCurrency;
                purchased[item.Code] = bought + 1;
                progress.PurchasedShopCountsJson = JsonSerializer.Serialize(purchased);
                var (coins, gems, itemCode) = granted.Value;
                return Result<PurchaseEventShopItemResponseDto>.Success(new PurchaseEventShopItemResponseDto(
                    false, item.Name, progress.CurrentCurrencyBalance, coins, gems, itemCode,
                    await _economyService.GetWalletAsync(currentUserId, ct)));
            }, ct);

        // Dùng lại khóa cho món khác là lỗi phía gọi, không được coi như đã đổi
        return result.IsSuccess && result.Value!.ItemName != item.Name
            ? Reject("IDEMPOTENCY_CONFLICT", "Khóa này đã dùng cho món khác.")
            : result;
    }

    /// <summary>Hết 72 giờ: tự nhận nhiệm vụ và mốc đã đạt mà người học chưa bấm, rồi báo một thông báo.</summary>
    private async Task GrantLeftoversAsync(Guid userId, DateTime now, CancellationToken ct)
    {
        var closedBefore = now - SeasonalEventPolicy.ClaimGrace;
        var oldest = now.AddDays(-60);
        var mine = await _db.UserEventProgresses.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => p.SeasonalEventId)
            .ToListAsync(ct);
        if (mine.Count == 0) return;

        var ended = await _db.SeasonalEvents.AsNoTracking()
            .Where(e => mine.Contains(e.Id) && !e.IsEmergencyDisabled && e.Status != SeasonalEventStatus.Draft &&
                        e.EndsAtUtc <= closedBefore && e.EndsAtUtc > oldest)
            .Select(e => e.Id)
            .ToListAsync(ct);

        foreach (var eventId in ended)
        {
            // Sổ nhận cũng dùng làm cờ "đã quét" để mỗi sự kiện chỉ xử lý một lần
            if (await _db.EventClaims.AsNoTracking()
                    .AnyAsync(c => c.UserId == userId && c.SeasonalEventId == eventId && c.Kind == "closed", ct))
            {
                continue;
            }

            var ev = (await LoadFullAsync(eventId, tracked: false, ct))!;
            var progress = await _db.UserEventProgresses.AsNoTracking()
                .FirstAsync(p => p.UserId == userId && p.SeasonalEventId == eventId, ct);
            var claimedTasks = ParseStringSet(progress.ClaimedTaskCodesJson);
            foreach (var task in ev.Tasks.Where(t => !claimedTasks.Contains(t.Code) && GetTaskProgressValue(t.RuleType, progress) >= t.TargetValue))
            {
                await ClaimTaskCoreAsync(userId, ev, task, ct);
            }

            int granted = 0;
            var claimedTiers = ParseIntSet(progress.ClaimedTierOrdersJson);
            foreach (var tier in ev.RewardTiers.OrderBy(t => t.TierOrder).Where(t => !claimedTiers.Contains(t.TierOrder)))
            {
                if ((await ClaimTierCoreAsync(userId, ev, tier, ct)).IsSuccess) granted++;
            }

            _db.ChangeTracker.Clear();
            _db.EventClaims.Add(new EventClaim
            {
                UserId = userId, SeasonalEventId = eventId, Kind = "closed", RefKey = "done", CreatedAt = now, UpdatedAt = now
            });
            if (granted > 0)
            {
                _db.NotificationLogs.Add(new NotificationLog
                {
                    UserId = userId,
                    Category = NotificationCategory.SeasonalEvent,
                    Title = $"{ev.Name} đã khép lại",
                    Body = $"Chúng mình đã trao giúp bạn {granted} phần thưởng chưa nhận.",
                    SentDateLocal = DateOnly.FromDateTime(now.AddHours(7)),
                    SentAtUtc = now,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                _db.ChangeTracker.Clear(); // yêu cầu khác đã quét xong
            }
        }
    }

    public async Task<int> RecordActivityForActiveEventsAsync(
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

        if (activeIds.Count == 0) return 0;

        int drop = Math.Max(0, lessonsDelta) * SeasonalEventPolicy.LessonDrop +
                   Math.Max(0, practiceSessionsDelta) * SeasonalEventPolicy.PracticeDrop;

        var gate = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            for (int attempt = 1; ; attempt++)
            {
                var existing = await _db.UserEventProgresses
                    .Where(p => p.UserId == userId && activeIds.Contains(p.SeasonalEventId))
                    .ToDictionaryAsync(p => p.SeasonalEventId, ct);
                var touched = new List<UserEventProgress>();
                foreach (var eventId in activeIds)
                {
                    if (!existing.TryGetValue(eventId, out var prog))
                    {
                        prog = new UserEventProgress { UserId = userId, SeasonalEventId = eventId, CreatedAt = now, UpdatedAt = now };
                        _db.UserEventProgresses.Add(prog);
                    }
                    else
                    {
                        await _db.Entry(prog).ReloadAsync(ct);
                    }

                    prog.LessonsCompletedInEvent += Math.Max(0, lessonsDelta);
                    prog.XpEarnedInEvent += Math.Max(0, xpDelta);
                    prog.PerfectLessonsInEvent += Math.Max(0, perfectLessonsDelta);
                    prog.SpeakingCompletedInEvent += Math.Max(0, speakingDelta);
                    prog.PracticeSessionsInEvent += Math.Max(0, practiceSessionsDelta);
                    prog.EarnedCurrencyTotal += drop;
                    prog.CurrentCurrencyBalance += drop;
                    prog.Version++;
                    prog.MarkUpdated(now);
                    touched.Add(prog);
                }

                try
                {
                    await _db.SaveChangesAsync(ct);
                    return drop;
                }
                catch (DbUpdateException) when (attempt < 3)
                {
                    foreach (var prog in touched) _db.Entry(prog).State = EntityState.Detached;
                }
            }
        }
        finally
        {
            gate.Release();
        }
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

        static bool Text(string? value, int most, int least = 1) => (value?.Trim().Length ?? 0) is var length && length >= least && length <= most;
        if (!Text(request.Code, 80) || !Text(request.Name, 160) || !Text(request.Description, 600, 0) ||
            !Text(request.CurrencyCode, 60) || !Text(request.CurrencyName, 80) || !Text(request.CurrencyEmoji, 16, 0) ||
            !Text(request.BannerTitle, 160) || !Text(request.BannerSubtitle, 300, 0) ||
            !Text(request.MascotHatKey, 60, 0) || !Text(request.SoundThemeKey, 60, 0))
        {
            return Result<SeasonalEventSummaryDto>.Failure("INVALID_TEXT", "Mã, tên, tiền sự kiện và tiêu đề biển không được để trống hay quá dài.");
        }

        if (!string.IsNullOrWhiteSpace(request.TimeZoneId) && !TimeZoneInfo.TryFindSystemTimeZoneById(request.TimeZoneId.Trim(), out _))
        {
            return Result<SeasonalEventSummaryDto>.Failure("INVALID_TIME_ZONE", "Không có múi giờ này.");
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
        bool running = false;
        if (eventId.HasValue)
        {
            entity = await LoadFullAsync(eventId.Value, tracked: true, ct)
                ?? throw new KeyNotFoundException("Không tìm thấy sự kiện.");
            running = SeasonalEventPolicy.IsEventActiveAt(entity.StartsAtUtc, entity.EndsAtUtc, entity.Status, entity.IsEmergencyDisabled, now);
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
        entity.CurrencyEmoji = string.Empty;
        entity.BannerTitle = request.BannerTitle.Trim();
        entity.BannerSubtitle = request.BannerSubtitle.Trim();
        entity.AccentHexLight = request.AccentHexLight.Trim();
        entity.AccentHexDark = request.AccentHexDark.Trim();
        entity.SurfaceTintHexLight = request.SurfaceTintHexLight.Trim();
        entity.SurfaceTintHexDark = request.SurfaceTintHexDark.Trim();
        entity.MascotHatKey = string.IsNullOrWhiteSpace(request.MascotHatKey) ? "none" : request.MascotHatKey.Trim();
        entity.SoundThemeKey = string.IsNullOrWhiteSpace(request.SoundThemeKey) ? "default" : request.SoundThemeKey.Trim();
        entity.MarkUpdated(now);

        var contentError = await ApplyContentAsync(entity, request, running, now, ct);
        if (contentError is not null)
        {
            _db.ChangeTracker.Clear();
            return Result<SeasonalEventSummaryDto>.Failure(contentError.Value.Code, contentError.Value.Message);
        }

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

    public async Task<Result<AdminEventConfigDto>> AdminGetEventAsync(Guid eventId, CancellationToken ct = default)
    {
        var e = await LoadFullAsync(eventId, tracked: false, ct);
        if (e is null) return Result<AdminEventConfigDto>.Failure("EVENT_NOT_FOUND", "Không tìm thấy sự kiện.");

        bool running = SeasonalEventPolicy.IsEventActiveAt(e.StartsAtUtc, e.EndsAtUtc, e.Status, e.IsEmergencyDisabled, _clock.UtcNow);
        return Result<AdminEventConfigDto>.Success(new AdminEventConfigDto(e.Id, running, new AdminUpsertSeasonalEventRequest(
            e.Code, e.Name, e.Description, e.StartsAtUtc, e.EndsAtUtc, e.TimeZoneId, e.Priority, e.Status,
            e.CurrencyCode, e.CurrencyName, e.CurrencyEmoji, e.BannerTitle, e.BannerSubtitle,
            e.AccentHexLight, e.AccentHexDark, e.SurfaceTintHexLight, e.SurfaceTintHexDark, e.MascotHatKey, e.SoundThemeKey,
            e.Tasks.OrderBy(t => t.SortOrder)
                .Select(t => new AdminEventTaskInput(t.Code, t.Title, t.Description, t.RuleType, t.TargetValue, t.CurrencyReward)).ToList(),
            e.RewardTiers.OrderBy(t => t.TierOrder)
                .Select(t => new AdminEventTierInput(t.TierOrder, t.RequiredCurrency, t.Title, t.RewardKind, t.RewardAmount, t.RewardItemCode)).ToList(),
            e.DailyGifts.OrderBy(g => g.Step)
                .Select(g => new AdminEventDailyGiftInput(g.Step, g.RequiredLessons, g.CurrencyReward)).ToList(),
            e.ShopItems.OrderBy(i => i.SortOrder)
                .Select(i => new AdminEventShopItemInput(i.Code, i.Name, i.Description, i.CostEventCurrency,
                    i.MaxPurchasesPerUser, i.RewardKind, i.RewardAmount, i.RewardItemCode)).ToList())));
    }

    public async Task<IReadOnlyList<AdminRewardOptionDto>> AdminListRewardOptionsAsync(CancellationToken ct = default)
    {
        var items = await _db.ShopItems.AsNoTracking().Where(i => i.IsActive)
            .Select(i => new AdminRewardOptionDto(EventRewardKind.ShopItem, i.Code, i.Name)).ToListAsync(ct);
        var parts = await _db.AvatarParts.AsNoTracking().Where(p => p.IsActive && p.ShopItemCode != null)
            .Select(p => new AdminRewardOptionDto(EventRewardKind.AvatarPart, p.Code, p.Name)).ToListAsync(ct);
        var titles = await _db.ProfileTitles.AsNoTracking().Where(t => t.IsActive && t.ShopItemCode != null)
            .Select(t => new AdminRewardOptionDto(EventRewardKind.Title, t.Code, t.Name)).ToListAsync(ct);
        return [.. items, .. parts, .. titles];
    }

    /// <summary>Ghi nhiệm vụ, mốc, quà ngày và đổi quà. Danh sách null nghĩa là giữ nguyên.</summary>
    private async Task<(string Code, string Message)?> ApplyContentAsync(
        SeasonalEvent entity, AdminUpsertSeasonalEventRequest request, bool running, DateTime now, CancellationToken ct)
    {
        var rewards = (request.RewardTiers?.Select(t => (t.RewardKind, t.RewardAmount, t.RewardItemCode)) ?? [])
            .Concat(request.ShopItems?.Select(i => (i.RewardKind, i.RewardAmount, i.RewardItemCode)) ?? []);
        foreach (var (kind, amount, code) in rewards)
        {
            if (kind is EventRewardKind.Coins or EventRewardKind.Gems)
            {
                if (amount <= 0) return ("INVALID_REWARD", "Số xu hoặc kim cương thưởng phải lớn hơn 0.");
            }
            else if (await ResolveItemCodeAsync(kind, code, ct) is null)
            {
                return ("REWARD_ITEM_MISSING", $"Không tìm thấy phần thưởng \"{code}\".");
            }
        }

        if (request.Tasks?.Any(t => t.TargetValue <= 0 || t.CurrencyReward <= 0 || string.IsNullOrWhiteSpace(t.Code)) == true ||
            request.RewardTiers?.Any(t => t.RequiredCurrency <= 0) == true ||
            request.DailyGifts?.Any(g => g.RequiredLessons <= 0 || g.CurrencyReward <= 0) == true ||
            request.ShopItems?.Any(i => i.CostEventCurrency <= 0 || string.IsNullOrWhiteSpace(i.Code)) == true)
        {
            return ("INVALID_CONTENT", "Mã không được để trống và các số lượng phải lớn hơn 0.");
        }

        var locked = ("EVENT_RUNNING_LOCKED", "Sự kiện đang chạy: không được xóa mục hay đổi số lượng yêu cầu.");

        if (request.Tasks is { } tasks &&
            !Sync(entity.Tasks, tasks, t => t.Code, i => i.Code.Trim(), running,
                (t, i) => t.TargetValue == i.TargetValue,
                () => new EventTask { SeasonalEventId = entity.Id, CreatedAt = now },
                (t, i, order) =>
                {
                    (t.Code, t.Title, t.Description, t.RuleType) = (i.Code.Trim(), i.Title.Trim(), i.Description.Trim(), i.RuleType);
                    (t.TargetValue, t.CurrencyReward, t.SortOrder, t.UpdatedAt) = (i.TargetValue, i.CurrencyReward, order, now);
                }))
        {
            return locked;
        }

        if (request.RewardTiers is { } tiers &&
            !Sync(entity.RewardTiers, tiers, t => t.TierOrder.ToString(), i => i.TierOrder.ToString(), running,
                (t, i) => t.RequiredCurrency == i.RequiredCurrency,
                () => new EventRewardTier { SeasonalEventId = entity.Id, CreatedAt = now },
                (t, i, _) =>
                {
                    (t.TierOrder, t.RequiredCurrency, t.Title, t.RewardKind) = (i.TierOrder, i.RequiredCurrency, i.Title.Trim(), i.RewardKind);
                    (t.RewardAmount, t.RewardItemCode, t.UpdatedAt) = (i.RewardAmount, i.RewardItemCode, now);
                }))
        {
            return locked;
        }

        if (request.DailyGifts is { } gifts &&
            !Sync(entity.DailyGifts, gifts, g => g.Step.ToString(), i => i.Step.ToString(), running,
                (g, i) => g.RequiredLessons == i.RequiredLessons,
                () => new EventDailyGift { SeasonalEventId = entity.Id, CreatedAt = now },
                (g, i, _) => (g.Step, g.RequiredLessons, g.CurrencyReward, g.UpdatedAt) = (i.Step, i.RequiredLessons, i.CurrencyReward, now)))
        {
            return locked;
        }

        if (request.ShopItems is { } shop &&
            !Sync(entity.ShopItems, shop, i => i.Code, i => i.Code.Trim(), running,
                (s, i) => s.CostEventCurrency == i.CostEventCurrency,
                () => new EventShopItem { SeasonalEventId = entity.Id, CreatedAt = now },
                (s, i, order) =>
                {
                    (s.Code, s.Name, s.Description, s.CostEventCurrency) = (i.Code.Trim(), i.Name.Trim(), i.Description.Trim(), i.CostEventCurrency);
                    (s.MaxPurchasesPerUser, s.RewardKind, s.RewardAmount, s.RewardItemCode) = (i.MaxPurchasesPerUser, i.RewardKind, i.RewardAmount, i.RewardItemCode);
                    (s.SortOrder, s.UpdatedAt) = (order, now);
                }))
        {
            return locked;
        }

        bool publishing = entity.Status is SeasonalEventStatus.Active or SeasonalEventStatus.Scheduled;
        return publishing && request.Tasks is not null && (entity.Tasks.Count == 0 || entity.RewardTiers.Count == 0)
            ? ("EVENT_INCOMPLETE", "Cần ít nhất 1 thử thách và 1 mốc thưởng mới được xuất bản.")
            : null;
    }

    private bool Sync<TEntity, TInput>(
        ICollection<TEntity> current, IReadOnlyList<TInput> wanted,
        Func<TEntity, string> entityKey, Func<TInput, string> inputKey, bool running,
        Func<TEntity, TInput, bool> sameRequirement, Func<TEntity> create, Action<TEntity, TInput, int> apply)
        where TEntity : BaseEntity
    {
        var keys = wanted.Select(inputKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (keys.Count != wanted.Count) return false;

        var removed = current.Where(e => !keys.Contains(entityKey(e))).ToList();
        if (running && removed.Count > 0) return false;
        foreach (var entity in removed)
        {
            current.Remove(entity);
            _db.Remove(entity);
        }

        var byKey = current.ToDictionary(entityKey, StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < wanted.Count; index++)
        {
            var input = wanted[index];
            if (byKey.TryGetValue(inputKey(input), out var existing))
            {
                if (running && !sameRequirement(existing, input)) return false;
                apply(existing, input, index + 1);
            }
            else
            {
                var added = create();
                apply(added, input, index + 1);
                _db.Add(added);
            }
        }

        return true;
    }

    // ==================== PHẦN THƯỞNG ====================

    /// <summary>Mã món trong túi đồ tương ứng với phần thưởng; null nếu không tồn tại.</summary>
    private async Task<string?> ResolveItemCodeAsync(EventRewardKind kind, string? code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        string? shopCode = kind switch
        {
            EventRewardKind.ShopItem => code,
            EventRewardKind.AvatarPart => await _db.AvatarParts.AsNoTracking()
                .Where(p => p.Code == code || p.ShopItemCode == code).Select(p => p.ShopItemCode).FirstOrDefaultAsync(ct),
            EventRewardKind.Title => await _db.ProfileTitles.AsNoTracking()
                .Where(t => t.Code == code || t.ShopItemCode == code).Select(t => t.ShopItemCode).FirstOrDefaultAsync(ct),
            _ => null
        };
        return shopCode is not null && await _db.ShopItems.AsNoTracking().AnyAsync(i => i.Code == shopCode, ct) ? shopCode : null;
    }

    private async Task<Result<(int Coins, int Gems, string? ItemCode)>> GrantEventRewardAsync(
        Guid userId,
        EventRewardKind kind,
        int amount,
        string? itemCode,
        string idempotencyKey,
        string referenceId,
        string note,
        CancellationToken ct)
    {
        static Result<(int, int, string?)> Missing(string message) =>
            Result<(int, int, string?)>.Failure("REWARD_ITEM_MISSING", message);

        if (kind is EventRewardKind.Coins or EventRewardKind.Gems)
        {
            var currency = kind == EventRewardKind.Coins ? CurrencyType.Coin : CurrencyType.Gem;
            var res = await _economyService.CreditAsync(
                userId, currency, amount, WalletTransactionReason.EventReward,
                idempotencyKey, referenceId, note, enforceDailyCoinCap: false, ct);
            if (!res.IsSuccess || res.Value is null)
            {
                return Result<(int, int, string?)>.Failure(res.ErrorCode ?? "REWARD_FAILED", res.ErrorMessage ?? "Không trao được phần thưởng.");
            }

            return Result<(int, int, string?)>.Success(currency == CurrencyType.Coin
                ? (res.Value.Amount, 0, null)
                : (0, res.Value.Amount, null));
        }

        string? shopCode = await ResolveItemCodeAsync(kind, itemCode, ct);
        if (shopCode is null) return Missing($"Phần thưởng \"{itemCode}\" chưa được cấu hình đúng. Bạn chưa bị trừ gì.");

        var now = _clock.UtcNow;
        var shopItem = await _db.ShopItems.AsNoTracking().FirstAsync(i => i.Code == shopCode, ct);
        var inv = await _db.UserInventoryItems.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.UserId == userId && u.ShopItemId == shopItem.Id, ct);
        var available = inv is { IsDeleted: false, Quantity: > 0 } && (inv.ExpiresAtUtc is null || inv.ExpiresAtUtc > now);
        int granted = Math.Max(1, amount);
        var expiry = shopItem.DurationMinutes is { } minutes
            ? (available && inv!.ExpiresAtUtc > now ? inv.ExpiresAtUtc.Value : now).AddMinutes((double)minutes * granted)
            : available ? inv!.ExpiresAtUtc : (DateTime?)null;
        if (inv is null)
        {
            _db.UserInventoryItems.Add(new UserInventoryItem
            {
                UserId = userId, ShopItemId = shopItem.Id, Quantity = granted, ExpiresAtUtc = expiry, CreatedAt = now, UpdatedAt = now
            });
        }
        else if (kind == EventRewardKind.ShopItem || !available)
        {
            inv.Quantity = (available ? inv.Quantity : 0) + granted;
            inv.ExpiresAtUtc = expiry;
            inv.IsDeleted = false;
            inv.MarkUpdated(now);
        }

        return Result<(int, int, string?)>.Success((0, 0, itemCode));
    }

    private async Task<UserEventProgress> GetOrCreateProgressAsync(Guid userId, Guid eventId, DateTime now, CancellationToken ct)
    {
        var prog = await _db.UserEventProgresses
            .FirstOrDefaultAsync(p => p.UserId == userId && p.SeasonalEventId == eventId, ct);
        if (prog is not null) return prog;

        prog = new UserEventProgress { UserId = userId, SeasonalEventId = eventId, CreatedAt = now, UpdatedAt = now };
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
