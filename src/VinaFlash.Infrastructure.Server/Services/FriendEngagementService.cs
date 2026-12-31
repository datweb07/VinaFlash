using VinaFlash.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class FriendEngagementService : IFriendEngagementService
{
    private readonly AppDbContext _db;
    private readonly IEconomyService _economyService;
    private readonly IXpStreakCalculator _xpCalculator;
    private readonly IDateTimeProvider _clock;
    private readonly IAgeGuard _ageGuard;

    private readonly INotificationService _notifications;

    public FriendEngagementService(
        AppDbContext db,
        IEconomyService economyService,
        IXpStreakCalculator xpCalculator,
        IDateTimeProvider clock,
        IAgeGuard ageGuard,
        INotificationService notifications)
    {
        _notifications = notifications;
        _db = db;
        _economyService = economyService;
        _xpCalculator = xpCalculator;
        _clock = clock;
        _ageGuard = ageGuard;
    }

    public async Task<IReadOnlyList<GiftCatalogItemDto>> GetGiftCatalogAsync(Guid currentUserId, CancellationToken ct = default)
    {
        var giftItems = await _db.ShopItems
            .AsNoTracking()
            .Where(i => i.IsActive && i.Category == ShopItemCategory.Gift)
            .OrderBy(i => i.SortOrder)
            .ToListAsync(ct);

        var now = _clock.UtcNow;
        var ownedMap = await _db.UserInventoryItems
            .AsNoTracking()
            .Where(u => u.UserId == currentUserId && u.Quantity > 0 && (u.ExpiresAtUtc == null || u.ExpiresAtUtc > now))
            .ToDictionaryAsync(u => u.ShopItemId, u => u.Quantity, ct);

        return giftItems.Select(i =>
        {
            var (rewardKind, rewardAmount) = ResolveGiftReward(i.Code);
            return new GiftCatalogItemDto(
                GiftCode: i.Code,
                Name: i.Name,
                Description: i.Description,
                CostCoins: i.Price,
                RewardKind: rewardKind,
                RewardAmount: rewardAmount,
                OwnedInInventory: ownedMap.GetValueOrDefault(i.Id, 0));
        }).ToList();
    }

    public async Task<IReadOnlyList<GiftInboxItemDto>> GetGiftInboxAsync(Guid currentUserId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var gifts = await _db.FriendGifts
            .Where(g => g.ReceiverUserId == currentUserId)
            .OrderBy(g => g.Status)
            .ThenByDescending(g => g.CreatedAt)
            .Take(50)
            .ToListAsync(ct);

        bool anyExpired = false;
        foreach (var g in gifts)
        {
            if (g.Status == GiftStatus.Pending && g.ExpiresAtUtc < now)
            {
                g.Status = GiftStatus.Expired;
                g.MarkUpdated(now);
                anyExpired = true;
            }
        }
        if (anyExpired)
        {
            await _db.SaveChangesAsync(ct);
        }

        if (gifts.Count == 0) return Array.Empty<GiftInboxItemDto>();

        var senderIds = gifts.Select(g => g.SenderUserId).Distinct().ToList();
        var displayNames = await _db.Users
            .AsNoTracking()
            .Where(u => senderIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var usernames = await _db.UserProfileCustomizations
            .AsNoTracking()
            .Where(c => senderIds.Contains(c.UserId))
            .ToDictionaryAsync(c => c.UserId, c => c.Username, ct);

        var avatarOf = await _db.LoadAvatarsAsync(senderIds, _clock.UtcNow, ct);

        return gifts.Select(g => ToInboxDto(
            g,
            displayNames.GetValueOrDefault(g.SenderUserId, "Bạn bè"),
            usernames.GetValueOrDefault(g.SenderUserId, $"learner_{g.SenderUserId.ToString("N")[..8]}")) with { SenderAvatar = avatarOf(g.SenderUserId) })
            .ToList();
    }

    public async Task<Result<GiftInboxItemDto>> SendGiftAsync(
        Guid currentUserId,
        SendGiftRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return Result<GiftInboxItemDto>.Failure("MISSING_IDEMPOTENCY_KEY", "Thiếu mã chống gửi lặp (IdempotencyKey).");
        }

        string idempKey = request.IdempotencyKey.Trim();

        // Idempotency: nếu đã gửi cùng IdempotencyKey -> trả về món quà cũ, không trừ xu 2 lần
        var existingGift = await _db.FriendGifts
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.IdempotencyKey == idempKey && g.SenderUserId == currentUserId, ct);

        if (existingGift is not null)
        {
            var senderName = await _db.Users.AsNoTracking()
                .Where(u => u.Id == currentUserId)
                .Select(u => u.DisplayName)
                .FirstOrDefaultAsync(ct) ?? "Bạn";
            var senderUsername = await _db.UserProfileCustomizations.AsNoTracking()
                .Where(c => c.UserId == currentUserId)
                .Select(c => c.Username)
                .FirstOrDefaultAsync(ct) ?? $"learner_{currentUserId.ToString("N")[..8]}";
            return Result<GiftInboxItemDto>.Success(ToInboxDto(existingGift, senderName, senderUsername));
        }

        var giftShopItem = await _db.ShopItems
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Code == request.GiftCode && i.Category == ShopItemCategory.Gift && i.IsActive, ct);

        if (giftShopItem is null || giftShopItem.Currency != CurrencyType.Coin)
        {
            return Result<GiftInboxItemDto>.Failure("GIFT_NOT_FOUND", "Vật phẩm quà tặng không tồn tại hoặc không hợp lệ.");
        }

        var sender = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == currentUserId, ct);
        if (sender is null)
        {
            return Result<GiftInboxItemDto>.Failure("USER_NOT_FOUND", "Không tìm thấy tài khoản gửi.");
        }

        var (userA, userB) = SocialPrivacyPolicy.NormalizePair(currentUserId, request.ReceiverUserId);
        var friendship = await _db.Friendships
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.UserAId == userA && f.UserBId == userB, ct);

        var now = _clock.UtcNow;
        var utcDayStart = now.Date;

        int completedLessons = await _db.LessonAttempts
            .AsNoTracking()
            .CountAsync(a => a.UserId == currentUserId && a.IsPassed, ct);

        int sentToday = await _db.FriendGifts
            .AsNoTracking()
            .CountAsync(g => g.SenderUserId == currentUserId && g.CreatedAt >= utcDayStart, ct);

        int sentToSameReceiverToday = await _db.FriendGifts
            .AsNoTracking()
            .CountAsync(g => g.SenderUserId == currentUserId &&
                             g.ReceiverUserId == request.ReceiverUserId &&
                             g.CreatedAt >= utcDayStart, ct);

        int receivedToday = await _db.FriendGifts
            .AsNoTracking()
            .CountAsync(g => g.ReceiverUserId == request.ReceiverUserId && g.CreatedAt >= utcDayStart, ct);

        var eligibility = new FriendEngagementPolicy.GiftEligibilityCheck(
            IsSelf: currentUserId == request.ReceiverUserId,
            IsAcceptedFriend: friendship?.Status == FriendshipStatus.Accepted &&
                              !await _ageGuard.IsRestrictedAsync(request.ReceiverUserId, ct),
            IsBlockedEitherWay: friendship?.Status == FriendshipStatus.Blocked,
            SenderAccountAge: now - sender.CreatedAt,
            SenderCompletedLessons: completedLessons,
            GiftsSentTodayBySender: sentToday,
            GiftsSentTodayToSameReceiver: sentToSameReceiverToday,
            GiftsReceivedTodayByReceiver: receivedToday);

        var (allowed, errCode, errMsg) = FriendEngagementPolicy.ValidateGiftSend(eligibility);
        if (!allowed)
        {
            return Result<GiftInboxItemDto>.Failure(errCode!, errMsg!);
        }

        // Thanh toán: ưu tiên trừ túi đồ nếu user đang có sẵn vật phẩm quà tặng, ngược lại trừ Xu qua sổ cái bất biến
        bool consumedInventory = false;
        if (request.UseInventoryIfAvailable)
        {
            var inv = await _db.UserInventoryItems
                .FirstOrDefaultAsync(u => u.UserId == currentUserId && u.ShopItemId == giftShopItem.Id && u.Quantity > 0 &&
                    (u.ExpiresAtUtc == null || u.ExpiresAtUtc > now), ct);
            if (inv is not null)
            {
                inv.Quantity -= 1;
                inv.MarkUpdated(now);
                consumedInventory = true;
            }
        }

        if (!consumedInventory)
        {
            var debit = await _economyService.DebitAsync(
                userId: currentUserId,
                currency: CurrencyType.Coin,
                amount: giftShopItem.Price,
                reason: WalletTransactionReason.GiftSent,
                idempotencyKey: $"gift_send:{idempKey}",
                referenceId: giftShopItem.Code,
                note: $"Tặng quà {giftShopItem.Name}",
                ct: ct);

            if (!debit.IsSuccess)
            {
                return Result<GiftInboxItemDto>.Failure(debit.ErrorCode ?? "INSUFFICIENT_COINS", debit.ErrorMessage ?? "Không đủ Xu để gửi quà.");
            }
        }

        var (rewardKind, rewardAmount) = ResolveGiftReward(giftShopItem.Code);
        var gift = new FriendGift
        {
            SenderUserId = currentUserId,
            ReceiverUserId = request.ReceiverUserId,
            GiftCode = giftShopItem.Code,
            GiftName = giftShopItem.Name,
            RewardKind = rewardKind,
            RewardAmount = rewardAmount,
            PresetMessageCode = string.IsNullOrWhiteSpace(request.PresetMessageCode) ? "msg_keep_going" : request.PresetMessageCode.Trim(),
            Status = GiftStatus.Pending,
            IdempotencyKey = idempKey,
            ExpiresAtUtc = now.AddDays(7),
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.FriendGifts.Add(gift);
        await _db.SaveChangesAsync(ct);
        await _notifications.TryDispatchAsync(new NotificationDispatchRequest(
            request.ReceiverUserId, NotificationCategory.GiftReceived, sender.DisplayName), ct);

        var senderCustUsername = await _db.UserProfileCustomizations.AsNoTracking()
            .Where(c => c.UserId == currentUserId)
            .Select(c => c.Username)
            .FirstOrDefaultAsync(ct) ?? $"learner_{currentUserId.ToString("N")[..8]}";

        return Result<GiftInboxItemDto>.Success(ToInboxDto(gift, sender.DisplayName, senderCustUsername));
    }

    public async Task<Result<OpenGiftResponseDto>> OpenGiftAsync(
        Guid currentUserId,
        Guid giftId,
        CancellationToken ct = default)
    {
        // Chống IDOR: chỉ người nhận mới được mở hộp quà của mình
        var gift = await _db.FriendGifts
            .FirstOrDefaultAsync(g => g.Id == giftId && g.ReceiverUserId == currentUserId, ct);

        if (gift is null)
        {
            return Result<OpenGiftResponseDto>.Failure("GIFT_NOT_FOUND", "Không tìm thấy hộp quà này.");
        }

        if (gift.Status == GiftStatus.Opened)
        {
            var walletExisting = await _economyService.GetWalletAsync(currentUserId, ct);
            return Result<OpenGiftResponseDto>.Success(new OpenGiftResponseDto(
                gift.Id, IsAlreadyOpened: true, gift.GiftName, gift.RewardKind, 0, walletExisting));
        }

        var now = _clock.UtcNow;
        if (gift.Status == GiftStatus.Expired || gift.ExpiresAtUtc < now)
        {
            gift.Status = GiftStatus.Expired;
            gift.MarkUpdated(now);
            await _db.SaveChangesAsync(ct);
            return Result<OpenGiftResponseDto>.Failure("GIFT_EXPIRED", "Hộp quà này đã hết hạn mở.");
        }

        if (gift.RewardKind == GiftRewardKind.Coins)
        {
            var credit = await _economyService.CreditAsync(
                userId: currentUserId,
                currency: CurrencyType.Coin,
                amount: gift.RewardAmount,
                reason: WalletTransactionReason.GiftOpened,
                idempotencyKey: $"gift_open:{gift.Id:N}",
                referenceId: gift.GiftCode,
                note: $"Mở quà: {gift.GiftName}",
                enforceDailyCoinCap: false,
                ct: ct);

            if (!credit.IsSuccess)
            {
                return Result<OpenGiftResponseDto>.Failure(credit.ErrorCode ?? "CREDIT_FAILED", credit.ErrorMessage ?? "Không thể nhận thưởng từ hộp quà.");
            }
        }
        else
        {
            string targetItemCode = gift.RewardKind == GiftRewardKind.XpBoost ? "xp_boost_15m" : "streak_freeze";
            var targetShopItem = await _db.ShopItems.AsNoTracking().FirstOrDefaultAsync(i => i.Code == targetItemCode, ct);
            if (targetShopItem is not null)
            {
                var inv = await _db.UserInventoryItems.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(u => u.UserId == currentUserId && u.ShopItemId == targetShopItem.Id, ct);
                var available = inv is { IsDeleted: false, Quantity: > 0 } && (inv.ExpiresAtUtc is null || inv.ExpiresAtUtc > now);
                var expiry = targetShopItem.DurationMinutes is { } minutes
                    ? (available && inv!.ExpiresAtUtc > now ? inv.ExpiresAtUtc.Value : now).AddMinutes((double)minutes * gift.RewardAmount)
                    : available ? inv!.ExpiresAtUtc : (DateTime?)null;
                if (inv is null)
                {
                    _db.UserInventoryItems.Add(new UserInventoryItem
                    {
                        UserId = currentUserId,
                        ShopItemId = targetShopItem.Id,
                        Quantity = gift.RewardAmount,
                        ExpiresAtUtc = expiry,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }
                else
                {
                    inv.Quantity = (available ? inv.Quantity : 0) + gift.RewardAmount;
                    inv.ExpiresAtUtc = expiry;
                    inv.IsDeleted = false;
                    inv.MarkUpdated(now);
                }
            }
        }

        gift.Status = GiftStatus.Opened;
        gift.OpenedAtUtc = now;
        gift.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);

        var wallet = await _economyService.GetWalletAsync(currentUserId, ct);
        return Result<OpenGiftResponseDto>.Success(new OpenGiftResponseDto(
            gift.Id, IsAlreadyOpened: false, gift.GiftName, gift.RewardKind, gift.RewardAmount, wallet));
    }

    public async Task<IReadOnlyList<FriendStreakDto>> GetFriendStreaksAsync(Guid currentUserId, CancellationToken ct = default)
    {
        var restrictedIds = _ageGuard.RestrictedUserIds();
        var friendships = await _db.Friendships
            .AsNoTracking()
            .Where(f => (f.UserAId == currentUserId || f.UserBId == currentUserId) &&
                        !restrictedIds.Contains(f.UserAId == currentUserId ? f.UserBId : f.UserAId) &&
                        f.Status == FriendshipStatus.Accepted)
            .ToListAsync(ct);

        if (friendships.Count == 0) return Array.Empty<FriendStreakDto>();

        var friendIds = friendships.Select(f => f.GetOtherUserId(currentUserId)).Distinct().ToList();
        var allIds = friendIds.Append(currentUserId).ToList();

        var streaks = await _db.FriendStreaks
            .AsNoTracking()
            .Where(s => s.UserAId == currentUserId || s.UserBId == currentUserId)
            .ToListAsync(ct);
        var streakByFriend = streaks.ToDictionary(s => s.GetOtherUserId(currentUserId));

        var timeZones = await _db.UserProfileStats
            .AsNoTracking()
            .Where(s => allIds.Contains(s.UserId))
            .ToDictionaryAsync(s => s.UserId, s => s.TimeZoneId, ct);

        var displayNames = await _db.Users
            .AsNoTracking()
            .Where(u => friendIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var usernames = await _db.UserProfileCustomizations
            .AsNoTracking()
            .Where(c => friendIds.Contains(c.UserId))
            .ToDictionaryAsync(c => c.UserId, c => c.Username, ct);
        var avatarOf = await _db.LoadAvatarsAsync(friendIds, _clock.UtcNow, ct);

        var now = _clock.UtcNow;
        var myToday = _xpCalculator.ResolveLocalDate(now, timeZones.GetValueOrDefault(currentUserId, "Asia/Ho_Chi_Minh"));

        return friendIds.Select(friendId =>
        {
            var friendToday = _xpCalculator.ResolveLocalDate(now, timeZones.GetValueOrDefault(friendId, "Asia/Ho_Chi_Minh"));
            streakByFriend.TryGetValue(friendId, out var fs);

            bool iAmA = currentUserId.CompareTo(friendId) <= 0;
            DateOnly? myLast = fs is null ? null : (iAmA ? fs.UserALastLocalDate : fs.UserBLastLocalDate);
            DateOnly? friendLast = fs is null ? null : (iAmA ? fs.UserBLastLocalDate : fs.UserALastLocalDate);
            DateTime? myLastNudge = fs is null ? null : (iAmA ? fs.LastNudgedByUserAAtUtc : fs.LastNudgedByUserBAtUtc);

            bool iStudiedToday = myLast.HasValue && myLast.Value >= myToday;
            bool friendStudiedToday = friendLast.HasValue && friendLast.Value >= friendToday;

            var view = FriendEngagementPolicy.GetEffectiveFriendStreak(
                fs?.LastCompletedSharedDate,
                fs?.CurrentStreak ?? 0,
                iAmA ? myToday : friendToday,
                iAmA ? friendToday : myToday,
                iStudiedToday,
                friendStudiedToday);

            bool canNudge = !friendStudiedToday && FriendEngagementPolicy.CanNudge(myLastNudge, now);

            return new FriendStreakDto(
                FriendUserId: friendId,
                FriendDisplayName: displayNames.GetValueOrDefault(friendId, "Bạn bè"),
                FriendUsername: usernames.GetValueOrDefault(friendId, $"learner_{friendId.ToString("N")[..8]}"),
                EffectiveStreak: view.EffectiveStreak,
                LongestStreak: fs?.LongestStreak ?? 0,
                IStudiedToday: iStudiedToday,
                FriendStudiedToday: friendStudiedToday,
                IsAtRisk: view.IsAtRisk,
                IsBroken: view.IsBroken,
                CanNudgeNow: canNudge,
                StatusMessage: view.GentleMessage) { Avatar = avatarOf(friendId) };
        })
        .OrderByDescending(x => x.EffectiveStreak)
        .ThenBy(x => x.FriendDisplayName)
        .ToList();
    }

    public async Task<Result<NudgeFriendResponseDto>> NudgeFriendAsync(
        Guid currentUserId,
        Guid friendUserId,
        CancellationToken ct = default)
    {
        var (userA, userB) = SocialPrivacyPolicy.NormalizePair(currentUserId, friendUserId);
        bool isFriend = await _db.Friendships
            .AsNoTracking()
            .AnyAsync(f => f.UserAId == userA && f.UserBId == userB && f.Status == FriendshipStatus.Accepted, ct);

        if (!isFriend || await _ageGuard.IsRestrictedAsync(friendUserId, ct))
        {
            return Result<NudgeFriendResponseDto>.Failure("NOT_FRIENDS", "Chỉ có thể nhắc học người đã kết bạn.");
        }

        var now = _clock.UtcNow;
        var fs = await _db.FriendStreaks.FirstOrDefaultAsync(s => s.UserAId == userA && s.UserBId == userB, ct);
        if (fs is null)
        {
            fs = new FriendStreak
            {
                UserAId = userA,
                UserBId = userB,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.FriendStreaks.Add(fs);
        }

        bool iAmA = currentUserId == userA;
        var lastNudge = iAmA ? fs.LastNudgedByUserAAtUtc : fs.LastNudgedByUserBAtUtc;
        if (!FriendEngagementPolicy.CanNudge(lastNudge, now))
        {
            return Result<NudgeFriendResponseDto>.Failure(
                "NUDGE_COOLDOWN",
                "Bạn vừa nhắc người bạn này rồi. Hãy đợi đủ 12 giờ giữa các lần nhắc để giữ trải nghiệm nhẹ nhàng nhé!");
        }

        if (iAmA) fs.LastNudgedByUserAAtUtc = now;
        else fs.LastNudgedByUserBAtUtc = now;
        fs.MarkUpdated(now);

        await _db.SaveChangesAsync(ct);
        var myName = await _db.Users.AsNoTracking().Where(u => u.Id == currentUserId).Select(u => u.DisplayName).FirstOrDefaultAsync(ct);
        await _notifications.TryDispatchAsync(new NotificationDispatchRequest(friendUserId, NotificationCategory.FriendNudge, myName), ct);

        return Result<NudgeFriendResponseDto>.Success(new NudgeFriendResponseDto(
            FriendUserId: friendUserId,
            Message: "Đã gửi lời nhắc học nhẹ nhàng tới bạn của bạn!",
            NextNudgeAvailableAtUtc: now.Add(FriendEngagementPolicy.NudgeCooldown)));
    }

    public async Task RecordStudyForFriendStreaksAndQuestsAsync(
        Guid userId,
        DateOnly userLocalDate,
        int xpEarned,
        CancellationToken ct = default)
    {
        if (xpEarned <= 0) return;

        var now = _clock.UtcNow;
        var friendships = await _db.Friendships
            .AsNoTracking()
            .Where(f => (f.UserAId == userId || f.UserBId == userId) && f.Status == FriendshipStatus.Accepted)
            .ToListAsync(ct);

        if (friendships.Count > 0)
        {
            var existingStreaks = await _db.FriendStreaks
                .Where(s => s.UserAId == userId || s.UserBId == userId)
                .ToListAsync(ct);
            var byPair = existingStreaks.ToDictionary(s => (s.UserAId, s.UserBId));

            foreach (var f in friendships)
            {
                if (!byPair.TryGetValue((f.UserAId, f.UserBId), out var fs))
                {
                    fs = new FriendStreak
                    {
                        UserAId = f.UserAId,
                        UserBId = f.UserBId,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _db.FriendStreaks.Add(fs);
                    byPair[(f.UserAId, f.UserBId)] = fs;
                }

                if (userId == fs.UserAId)
                {
                    if (!fs.UserALastLocalDate.HasValue || userLocalDate > fs.UserALastLocalDate.Value)
                        fs.UserALastLocalDate = userLocalDate;
                }
                else
                {
                    if (!fs.UserBLastLocalDate.HasValue || userLocalDate > fs.UserBLastLocalDate.Value)
                        fs.UserBLastLocalDate = userLocalDate;
                }

                var eval = FriendEngagementPolicy.EvaluateFriendStreakStudy(
                    fs.LastCompletedSharedDate,
                    fs.CurrentStreak,
                    fs.LongestStreak,
                    fs.UserALastLocalDate,
                    fs.UserBLastLocalDate);

                fs.CurrentStreak = eval.NewStreak;
                fs.LongestStreak = eval.NewLongestStreak;
                fs.LastCompletedSharedDate = eval.NewLastCompletedSharedDate;
                fs.MarkUpdated(now);
            }
        }

        // Cập nhật XP cho các Friends Quest tuần hiện tại
        string weekKey = FriendEngagementPolicy.GetIsoWeekKey(now);
        var activeQuests = await _db.FriendsQuests
            .Where(q => q.WeekKey == weekKey &&
                        (q.UserAId == userId || q.UserBId == userId) &&
                        q.Status != FriendsQuestStatus.Expired)
            .ToListAsync(ct);

        foreach (var q in activeQuests)
        {
            if (q.UserAId == userId) q.UserAXp += xpEarned;
            else q.UserBXp += xpEarned;

            if (FriendEngagementPolicy.IsQuestCompleted(q.UserAXp, q.UserBXp, q.TargetXp))
            {
                q.Status = FriendsQuestStatus.Completed;
            }
            q.MarkUpdated(now);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<FriendsQuestDto>> GetActiveFriendsQuestsAsync(Guid currentUserId, CancellationToken ct = default)
    {
        string weekKey = FriendEngagementPolicy.GetIsoWeekKey(_clock.UtcNow);
        var quests = await _db.FriendsQuests
            .AsNoTracking()
            .Where(q => q.WeekKey == weekKey && (q.UserAId == currentUserId || q.UserBId == currentUserId))
            .OrderByDescending(q => q.UpdatedAt)
            .ToListAsync(ct);

        if (quests.Count == 0) return Array.Empty<FriendsQuestDto>();

        var partnerIds = quests.Select(q => q.UserAId == currentUserId ? q.UserBId : q.UserAId).Distinct().ToList();
        var displayNames = await _db.Users.AsNoTracking()
            .Where(u => partnerIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        var usernames = await _db.UserProfileCustomizations.AsNoTracking()
            .Where(c => partnerIds.Contains(c.UserId))
            .ToDictionaryAsync(c => c.UserId, c => c.Username, ct);
        var avatarOf = await _db.LoadAvatarsAsync(partnerIds, _clock.UtcNow, ct);

        return quests.Select(q =>
        {
            Guid partnerId = q.UserAId == currentUserId ? q.UserBId : q.UserAId;
            return ToQuestDto(
                q,
                currentUserId,
                partnerId,
                displayNames.GetValueOrDefault(partnerId, "Bạn đồng hành"),
                usernames.GetValueOrDefault(partnerId, $"learner_{partnerId.ToString("N")[..8]}")) with { PartnerAvatar = avatarOf(partnerId) };
        }).ToList();
    }

    public async Task<Result<FriendsQuestDto>> StartOrGetWeeklyQuestAsync(
        Guid currentUserId,
        Guid friendUserId,
        CancellationToken ct = default)
    {
        var (userA, userB) = SocialPrivacyPolicy.NormalizePair(currentUserId, friendUserId);
        bool isFriend = await _db.Friendships
            .AsNoTracking()
            .AnyAsync(f => f.UserAId == userA && f.UserBId == userB && f.Status == FriendshipStatus.Accepted, ct);

        if (!isFriend || await _ageGuard.IsRestrictedAsync(friendUserId, ct))
        {
            return Result<FriendsQuestDto>.Failure("NOT_FRIENDS", "Chỉ có thể mở nhiệm vụ chung với người đã kết bạn.");
        }

        var now = _clock.UtcNow;
        string weekKey = FriendEngagementPolicy.GetIsoWeekKey(now);

        var quest = await _db.FriendsQuests
            .FirstOrDefaultAsync(q => q.UserAId == userA && q.UserBId == userB && q.WeekKey == weekKey, ct);

        if (quest is null)
        {
            quest = new FriendsQuest
            {
                UserAId = userA,
                UserBId = userB,
                WeekKey = weekKey,
                Title = $"Cùng nhau kiếm {FriendEngagementPolicy.DefaultWeeklyQuestTargetXp} XP tuần này",
                TargetXp = FriendEngagementPolicy.DefaultWeeklyQuestTargetXp,
                RewardCoins = 40,
                RewardGems = 5,
                Status = FriendsQuestStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.FriendsQuests.Add(quest);
            await _db.SaveChangesAsync(ct);
        }

        var partnerName = await _db.Users.AsNoTracking()
            .Where(u => u.Id == friendUserId)
            .Select(u => u.DisplayName)
            .FirstOrDefaultAsync(ct) ?? "Bạn đồng hành";

        var partnerUsername = await _db.UserProfileCustomizations.AsNoTracking()
            .Where(c => c.UserId == friendUserId)
            .Select(c => c.Username)
            .FirstOrDefaultAsync(ct) ?? $"learner_{friendUserId.ToString("N")[..8]}";

        return Result<FriendsQuestDto>.Success(ToQuestDto(quest, currentUserId, friendUserId, partnerName, partnerUsername));
    }

    public async Task<Result<ClaimFriendsQuestResponseDto>> ClaimFriendsQuestAsync(
        Guid currentUserId,
        Guid questId,
        CancellationToken ct = default)
    {
        var quest = await _db.FriendsQuests.FirstOrDefaultAsync(q => q.Id == questId, ct);
        if (quest is null)
        {
            return Result<ClaimFriendsQuestResponseDto>.Failure("QUEST_NOT_FOUND", "Không tìm thấy nhiệm vụ bạn bè.");
        }

        // Chống IDOR: chỉ thành viên của cặp nhiệm vụ mới được nhận thưởng
        if (quest.UserAId != currentUserId && quest.UserBId != currentUserId)
        {
            return Result<ClaimFriendsQuestResponseDto>.Failure("FORBIDDEN", "Bạn không thuộc nhiệm vụ bạn bè này.");
        }

        bool isCompleted = FriendEngagementPolicy.IsQuestCompleted(quest.UserAXp, quest.UserBXp, quest.TargetXp);
        if (!isCompleted)
        {
            return Result<ClaimFriendsQuestResponseDto>.Failure("QUEST_NOT_COMPLETED", "Hai bạn chưa đạt đủ XP mục tiêu của nhiệm vụ tuần.");
        }

        bool iAmA = quest.UserAId == currentUserId;
        bool alreadyClaimed = iAmA ? quest.UserAClaimed : quest.UserBClaimed;
        if (alreadyClaimed)
        {
            var walletNow = await _economyService.GetWalletAsync(currentUserId, ct);
            return Result<ClaimFriendsQuestResponseDto>.Success(new ClaimFriendsQuestResponseDto(
                quest.Id, IsAlreadyClaimed: true, 0, 0, walletNow));
        }

        string keyBase = $"fquest:{quest.Id:N}:{currentUserId:N}";
        int coinsAwarded = 0;
        if (quest.RewardCoins > 0)
        {
            var cRes = await _economyService.CreditAsync(
                currentUserId, CurrencyType.Coin, quest.RewardCoins, WalletTransactionReason.FriendsQuestReward,
                idempotencyKey: $"{keyBase}:coin", referenceId: quest.WeekKey,
                note: $"Thưởng nhiệm vụ bạn bè {quest.WeekKey}", enforceDailyCoinCap: false, ct: ct);
            if (cRes.IsSuccess && cRes.Value is not null) coinsAwarded = cRes.Value.Amount;
        }

        int gemsAwarded = 0;
        if (quest.RewardGems > 0)
        {
            var gRes = await _economyService.CreditAsync(
                currentUserId, CurrencyType.Gem, quest.RewardGems, WalletTransactionReason.FriendsQuestReward,
                idempotencyKey: $"{keyBase}:gem", referenceId: quest.WeekKey,
                note: $"Thưởng nhiệm vụ bạn bè {quest.WeekKey}", enforceDailyCoinCap: false, ct: ct);
            if (gRes.IsSuccess && gRes.Value is not null) gemsAwarded = gRes.Value.Amount;
        }

        if (iAmA) quest.UserAClaimed = true;
        else quest.UserBClaimed = true;
        quest.Status = FriendsQuestStatus.Completed;
        quest.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);

        var wallet = await _economyService.GetWalletAsync(currentUserId, ct);
        return Result<ClaimFriendsQuestResponseDto>.Success(new ClaimFriendsQuestResponseDto(
            quest.Id, IsAlreadyClaimed: false, coinsAwarded, gemsAwarded, wallet));
    }

    private static (GiftRewardKind Kind, int Amount) ResolveGiftReward(string giftCode) => giftCode.Trim().ToLowerInvariant() switch
    {
        "gift_lucky_coins" => (GiftRewardKind.Coins, 20),
        "gift_cheer_coffee" => (GiftRewardKind.Coins, 35),
        "gift_xp_boost" => (GiftRewardKind.XpBoost, 1),
        _ => (GiftRewardKind.Coins, 15)
    };

    private static GiftInboxItemDto ToInboxDto(FriendGift g, string senderDisplayName, string senderUsername) => new(
        GiftId: g.Id,
        SenderUserId: g.SenderUserId,
        SenderDisplayName: senderDisplayName,
        SenderUsername: senderUsername,
        GiftCode: g.GiftCode,
        GiftName: g.GiftName,
        RewardKind: g.RewardKind,
        RewardAmount: g.RewardAmount,
        MessageText: FriendEngagementPolicy.ResolvePresetMessage(g.PresetMessageCode),
        Status: g.Status,
        SentAtUtc: g.CreatedAt,
        ExpiresAtUtc: g.ExpiresAtUtc,
        OpenedAtUtc: g.OpenedAtUtc);

    private static FriendsQuestDto ToQuestDto(
        FriendsQuest q,
        Guid currentUserId,
        Guid partnerId,
        string partnerName,
        string partnerUsername)
    {
        bool iAmA = q.UserAId == currentUserId;
        int myXp = iAmA ? q.UserAXp : q.UserBXp;
        int partnerXp = iAmA ? q.UserBXp : q.UserAXp;
        bool isClaimed = iAmA ? q.UserAClaimed : q.UserBClaimed;

        return new FriendsQuestDto(
            QuestId: q.Id,
            WeekKey: q.WeekKey,
            PartnerUserId: partnerId,
            PartnerDisplayName: partnerName,
            PartnerUsername: partnerUsername,
            Title: q.Title,
            TargetXp: q.TargetXp,
            MyXp: myXp,
            PartnerXp: partnerXp,
            CombinedXp: myXp + partnerXp,
            RewardCoins: q.RewardCoins,
            RewardGems: q.RewardGems,
            IsCompleted: FriendEngagementPolicy.IsQuestCompleted(q.UserAXp, q.UserBXp, q.TargetXp),
            IsClaimed: isClaimed);
    }
}
