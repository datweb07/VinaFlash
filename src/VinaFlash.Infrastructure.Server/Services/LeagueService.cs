using VinaFlash.Application.Notifications;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class LeagueService : ILeagueService
{
    private readonly AppDbContext _db;
    private readonly IEconomyService _economyService;
    private readonly IDateTimeProvider _clock;
    private readonly IStreakService _streakService;

    private readonly INotificationService _notifications;

    public LeagueService(
        AppDbContext db,
        IEconomyService economyService,
        IDateTimeProvider clock,
        IStreakService streakService,
        INotificationService notifications)
    {
        _notifications = notifications;
        _db = db;
        _economyService = economyService;
        _clock = clock;
        _streakService = streakService;
    }

    public async Task<LeagueOverviewDto> GetMyLeagueOverviewAsync(Guid currentUserId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var (season, myMember, group) = await EnsureMemberInCurrentSeasonAsync(currentUserId, now, ct);

        var groupMembers = await _db.LeagueMembers
            .AsNoTracking()
            .Where(m => m.LeagueGroupId == group.Id)
            .ToListAsync(ct);

        var memberInputs = groupMembers.Select(m => new LeagueRulesEngine.MemberStandingInput(
            m.Id, m.UserId, m.WeeklyXp, m.LastXpEarnedAtUtc, m.CreatedAt, m.IsDisqualified)).ToList();

        var ranked = LeagueRulesEngine.RankEligibleMembers(memberInputs);
        var disqualified = memberInputs.Where(m => m.IsDisqualified).ToList();

        var allUserIds = groupMembers.Select(m => m.UserId).Distinct().ToList();
        var displayNames = await _db.Users.AsNoTracking()
            .Where(u => allUserIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        var usernames = await _db.UserProfileCustomizations.AsNoTracking()
            .Where(c => allUserIds.Contains(c.UserId))
            .ToDictionaryAsync(c => c.UserId, c => c.Username, ct);
        var avatarOf = await _db.LoadAvatarsAsync(allUserIds, _clock.UtcNow, ct);

        var (promoCount, demoCount) = LeagueRulesEngine.ComputeZoneCounts(group.Tier, ranked.Count);
        int demoStartRank = demoCount > 0 ? ranked.Count - demoCount + 1 : 0;

        var standings = new List<LeagueStandingEntryDto>(groupMembers.Count);
        int myRank = 0;

        for (int i = 0; i < ranked.Count; i++)
        {
            int rank = i + 1;
            var m = ranked[i];
            if (m.UserId == currentUserId) myRank = rank;

            standings.Add(new LeagueStandingEntryDto(
                Rank: rank,
                UserId: m.UserId,
                DisplayName: displayNames.GetValueOrDefault(m.UserId, "Học viên"),
                Username: usernames.GetValueOrDefault(m.UserId, $"learner_{m.UserId.ToString("N")[..8]}"),
                WeeklyXp: m.WeeklyXp,
                IsCurrentUser: m.UserId == currentUserId,
                Zone: LeagueRulesEngine.GetZoneLabel(group.Tier, rank, ranked.Count, false),
                IsDisqualified: false) { Avatar = avatarOf(m.UserId) });
        }

        foreach (var dq in disqualified)
        {
            standings.Add(new LeagueStandingEntryDto(
                Rank: 0,
                UserId: dq.UserId,
                DisplayName: displayNames.GetValueOrDefault(dq.UserId, "Học viên"),
                Username: usernames.GetValueOrDefault(dq.UserId, $"learner_{dq.UserId.ToString("N")[..8]}"),
                WeeklyXp: dq.WeeklyXp,
                IsCurrentUser: dq.UserId == currentUserId,
                Zone: "Disqualified",
                IsDisqualified: true) { Avatar = avatarOf(dq.UserId) });
        }

        // Kiểm tra xem người dùng có thưởng tuần trước chưa nhận không
        var pendingRow = await _db.LeagueMembers
            .AsNoTracking()
            .Include(m => m.Group)
            .ThenInclude(g => g!.Season)
            .Where(m => m.UserId == currentUserId &&
                        m.Outcome != LeagueOutcome.Pending &&
                        m.Outcome != LeagueOutcome.Disqualified &&
                        !m.RewardClaimed &&
                        (m.RewardCoins > 0 || m.RewardGems > 0 || m.Outcome == LeagueOutcome.Promoted))
            .OrderByDescending(m => m.UpdatedAt)
            .FirstOrDefaultAsync(ct);

        PendingLeagueRewardDto? pendingReward = pendingRow is null
            ? null
            : new PendingLeagueRewardDto(
                LeagueMemberId: pendingRow.Id,
                WeekKey: pendingRow.Group?.Season?.WeekKey ?? string.Empty,
                Tier: pendingRow.Tier,
                NextTier: pendingRow.NextTier ?? pendingRow.Tier,
                FinalRank: pendingRow.FinalRank ?? 0,
                Outcome: pendingRow.Outcome,
                RewardCoins: pendingRow.RewardCoins,
                RewardGems: pendingRow.RewardGems);

        return new LeagueOverviewDto(
            SeasonId: season.Id,
            WeekKey: season.WeekKey,
            Tier: group.Tier,
            TierNameVi: LeagueRulesEngine.GetTierNameVi(group.Tier),
            GroupNumber: group.GroupNumber,
            EndsAtUtc: season.EndsAtUtc,
            PromotionCutoffRank: promoCount,
            DemotionStartRank: demoStartRank,
            MyRank: myRank,
            MyWeeklyXp: myMember.WeeklyXp,
            IsMyAccountDisqualified: myMember.IsDisqualified,
            PendingReward: pendingReward,
            Standings: standings);
    }

    public async Task<Result<ClaimLeagueRewardResponseDto>> ClaimLastSeasonRewardAsync(
        Guid currentUserId,
        Guid leagueMemberId,
        CancellationToken ct = default)
    {
        var member = await _db.LeagueMembers
            .Include(m => m.Group)
            .ThenInclude(g => g!.Season)
            .FirstOrDefaultAsync(m => m.Id == leagueMemberId && m.UserId == currentUserId, ct);

        if (member is null)
        {
            return Result<ClaimLeagueRewardResponseDto>.Failure("REWARD_NOT_FOUND", "Không tìm thấy phần thưởng giải đấu này.");
        }

        if (member.Outcome is LeagueOutcome.Pending or LeagueOutcome.Disqualified)
        {
            return Result<ClaimLeagueRewardResponseDto>.Failure("REWARD_NOT_ELIGIBLE", "Mùa giải chưa chốt hoặc tài khoản không đủ điều kiện nhận thưởng.");
        }

        string weekKey = member.Group?.Season?.WeekKey ?? string.Empty;
        var nextTier = member.NextTier ?? member.Tier;

        if (member.RewardClaimed)
        {
            var w0 = await _economyService.GetWalletAsync(currentUserId, ct);
            return Result<ClaimLeagueRewardResponseDto>.Success(new ClaimLeagueRewardResponseDto(
                IsAlreadyClaimed: true, weekKey, member.FinalRank ?? 0, member.Outcome, nextTier, 0, 0, w0));
        }

        string keyBase = $"league_reward:{member.LeagueSeasonId:N}:{currentUserId:N}";
        int coinsAwarded = 0;
        if (member.RewardCoins > 0)
        {
            var cRes = await _economyService.CreditAsync(
                currentUserId, CurrencyType.Coin, member.RewardCoins, WalletTransactionReason.LeagueReward,
                idempotencyKey: $"{keyBase}:coin", referenceId: weekKey,
                note: $"Thưởng giải đấu tuần {weekKey} (Hạng #{member.FinalRank})",
                enforceDailyCoinCap: false, ct: ct);
            if (cRes.IsSuccess && cRes.Value is not null) coinsAwarded = cRes.Value.Amount;
        }

        int gemsAwarded = 0;
        if (member.RewardGems > 0)
        {
            var gRes = await _economyService.CreditAsync(
                currentUserId, CurrencyType.Gem, member.RewardGems, WalletTransactionReason.LeagueReward,
                idempotencyKey: $"{keyBase}:gem", referenceId: weekKey,
                note: $"Thưởng giải đấu tuần {weekKey} (Hạng #{member.FinalRank})",
                enforceDailyCoinCap: false, ct: ct);
            if (gRes.IsSuccess && gRes.Value is not null) gemsAwarded = gRes.Value.Amount;
        }

        var now = _clock.UtcNow;
        member.RewardClaimed = true;
        member.RewardClaimedAtUtc = now;
        member.MarkUpdated(now);

        // Nếu thăng hạng -> tự phát sự kiện lên Feed (GĐ8)
        if (member.Outcome == LeagueOutcome.Promoted)
        {
            string dedupe = $"league_promo:{member.LeagueSeasonId:N}:{currentUserId:N}";
            bool exists = await _db.ActivityEvents.AsNoTracking().AnyAsync(e => e.DedupeKey == dedupe, ct);
            if (!exists)
            {
                var visibility = await _db.UserProfileCustomizations.AsNoTracking()
                    .Where(c => c.UserId == currentUserId)
                    .Select(c => (ProfileVisibility?)c.Visibility)
                    .FirstOrDefaultAsync(ct) ?? ProfileVisibility.Private;

                _db.ActivityEvents.Add(new ActivityEvent
                {
                    UserId = currentUserId,
                    EventType = ActivityEventType.LeaguePromoted,
                    PayloadJson = $"{{\"leagueName\":\"{LeagueRulesEngine.GetTierNameVi(nextTier)}\"}}",
                    Visibility = visibility,
                    DedupeKey = dedupe,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }
        }

        await _db.SaveChangesAsync(ct);

        var wallet = await _economyService.GetWalletAsync(currentUserId, ct);
        return Result<ClaimLeagueRewardResponseDto>.Success(new ClaimLeagueRewardResponseDto(
            IsAlreadyClaimed: false, weekKey, member.FinalRank ?? 0, member.Outcome, nextTier, coinsAwarded, gemsAwarded, wallet));
    }

    public async Task<ScopedLeaderboardDto> GetScopedLeaderboardAsync(
        Guid currentUserId,
        LeaderboardScope scope,
        int limit = 50,
        CancellationToken ct = default)
    {
        int safeLimit = Math.Clamp(limit, 5, 100);
        var now = _clock.UtcNow;

        var friendships = await _db.Friendships.AsNoTracking()
            .Where(f => (f.UserAId == currentUserId || f.UserBId == currentUserId) &&
                        (f.Status == FriendshipStatus.Accepted || f.Status == FriendshipStatus.Blocked))
            .ToListAsync(ct);

        var blockedSet = friendships
            .Where(f => f.Status == FriendshipStatus.Blocked)
            .Select(f => f.GetOtherUserId(currentUserId))
            .ToHashSet();

        if (scope == LeaderboardScope.Friends)
        {
            var friendIds = friendships
                .Where(f => f.Status == FriendshipStatus.Accepted)
                .Select(f => f.GetOtherUserId(currentUserId))
                .Append(currentUserId)
                .Distinct()
                .ToList();

            var stats = await _db.UserProfileStats.AsNoTracking()
                .Where(s => friendIds.Contains(s.UserId))
                .OrderByDescending(s => s.TotalXp)
                .Take(safeLimit)
                .ToListAsync(ct);

            var friendStreaks = await _streakService.GetEffectiveManyAsync(stats, ct);
            var entries = await BuildScopedEntriesAsync(
                currentUserId,
                stats.Select(s => (s.UserId, s.TotalXp, friendStreaks[s.UserId])).ToList(),
                ct);
            return new ScopedLeaderboardDto(scope, "Bạn bè (Tổng XP)", entries);
        }

        if (scope == LeaderboardScope.Monthly)
        {
            var firstOfMonth = new DateOnly(now.Year, now.Month, 1);
            var monthlyRows = await _db.DailyActivities.AsNoTracking()
                .Where(d => d.ActivityDateLocal >= firstOfMonth && d.XpEarned > 0)
                .GroupBy(d => d.UserId)
                .Select(g => new { UserId = g.Key, MonthlyXp = g.Sum(x => x.XpEarned) })
                .OrderByDescending(x => x.MonthlyXp)
                .Take(safeLimit + blockedSet.Count)
                .ToListAsync(ct);

            var filtered = monthlyRows.Where(x => !blockedSet.Contains(x.UserId)).Take(safeLimit).ToList();
            var ids = filtered.Select(x => x.UserId).ToList();
            var streaks = await _streakService.GetEffectiveManyAsync(
                await _db.UserProfileStats.AsNoTracking().Where(s => ids.Contains(s.UserId)).ToListAsync(ct),
                ct);

            var entries = await BuildScopedEntriesAsync(
                currentUserId,
                filtered.Select(x => (x.UserId, x.MonthlyXp, streaks.GetValueOrDefault(x.UserId, 0))).ToList(),
                ct);
            return new ScopedLeaderboardDto(scope, $"Tháng {now.Month}/{now.Year}", entries);
        }

        // Default: AllTime
        var allTimeStats = await _db.UserProfileStats.AsNoTracking()
            .Where(s => s.TotalXp > 0)
            .OrderByDescending(s => s.TotalXp)
            .Take(safeLimit + blockedSet.Count)
            .ToListAsync(ct);

        var filteredAll = allTimeStats.Where(s => !blockedSet.Contains(s.UserId)).Take(safeLimit).ToList();
        var allStreaks = await _streakService.GetEffectiveManyAsync(filteredAll, ct);
        var allEntries = await BuildScopedEntriesAsync(
            currentUserId,
            filteredAll.Select(s => (s.UserId, s.TotalXp, allStreaks[s.UserId])).ToList(),
            ct);
        return new ScopedLeaderboardDto(LeaderboardScope.AllTime, "Tất cả thời gian", allEntries);
    }

    public async Task RecordWeeklyXpAndCheckAnomalyAsync(Guid userId, int xpEarned, CancellationToken ct = default)
    {
        if (xpEarned <= 0) return;

        var now = _clock.UtcNow;
        var (season, member, _) = await EnsureMemberInCurrentSeasonAsync(userId, now, ct);

        await _db.Entry(member).ReloadAsync(ct);
        var receivedAttempts = await _db.LessonAttempts.AsNoTracking()
            .Where(a => a.UserId == userId && a.CreatedAt >= season.StartsAtUtc && a.CreatedAt < season.EndsAtUtc && a.XpAwarded > 0)
            .Select(a => new { a.XpAwarded, a.CreatedAt }).ToListAsync(ct);
        member.WeeklyXp = checked((int)receivedAttempts.Sum(a => (long)a.XpAwarded));
        member.LastXpEarnedAtUtc = receivedAttempts.Count == 0 ? null : receivedAttempts.Max(a => a.CreatedAt);
        member.MarkUpdated(now);

        // Kiểm tra bất thường XP/giờ để đưa vào hàng đợi Admin xem xét
        var oneHourAgo = now.AddHours(-1);
        int xpLastHour = await _db.LessonAttempts.AsNoTracking()
            .Where(a => a.UserId == userId && a.CompletedAt >= oneHourAgo)
            .SumAsync(a => a.XpAwarded, ct);

        int threshold = LeagueRulesEngine.DefaultMaxXpPerHour;
        var (isAnomaly, reason) = LeagueRulesEngine.DetectXpPerHourAnomaly(xpLastHour, threshold);
        if (isAnomaly)
        {
            bool hasOpenFlag = await _db.XpAnomalyFlags.AsNoTracking()
                .AnyAsync(f => f.UserId == userId && f.WeekKey == season.WeekKey && f.Status == AnomalyFlagStatus.Open, ct);

            if (!hasOpenFlag)
            {
                _db.XpAnomalyFlags.Add(new XpAnomalyFlag
                {
                    UserId = userId,
                    WeekKey = season.WeekKey,
                    XpInWindow = xpLastHour,
                    ThresholdXpPerHour = threshold,
                    Reason = reason!,
                    Status = AnomalyFlagStatus.Open,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<LeagueSettlementSummaryDto> SettleWeekIdempotentAsync(string weekKey, CancellationToken ct = default)
    {
        var season = await _db.LeagueSeasons
            .Include(s => s.Groups)
            .ThenInclude(g => g.Members)
            .FirstOrDefaultAsync(s => s.WeekKey == weekKey, ct);

        if (season is null)
        {
            return new LeagueSettlementSummaryDto(weekKey, AlreadyFinalized: false, 0, 0, 0, 0);
        }

        // Idempotent guard: đã chốt rồi -> không bao giờ chốt lại hay trao thưởng lại
        if (season.IsFinalized)
        {
            return new LeagueSettlementSummaryDto(weekKey, AlreadyFinalized: true, 0, 0, 0, 0);
        }

        var now = _clock.UtcNow;
        int groupsProcessed = 0;
        int membersFinalized = 0;
        int promotedCount = 0;
        int demotedCount = 0;

        foreach (var group in season.Groups)
        {
            var inputs = group.Members.Select(m => new LeagueRulesEngine.MemberStandingInput(
                m.Id, m.UserId, m.WeeklyXp, m.LastXpEarnedAtUtc, m.CreatedAt, m.IsDisqualified)).ToList();

            var settled = LeagueRulesEngine.SettleGroup(group.Tier, inputs);
            var byId = group.Members.ToDictionary(m => m.Id);

            foreach (var res in settled)
            {
                if (!byId.TryGetValue(res.MemberId, out var member)) continue;

                member.FinalRank = res.FinalRank;
                member.Outcome = res.Outcome;
                member.NextTier = res.NextTier;
                member.RewardCoins = res.RewardCoins;
                member.RewardGems = res.RewardGems;
                member.MarkUpdated(now);

                membersFinalized++;
                if (res.Outcome == LeagueOutcome.Promoted) promotedCount++;
                else if (res.Outcome == LeagueOutcome.Demoted) demotedCount++;
            }

            groupsProcessed++;
        }

        season.IsFinalized = true;
        season.FinalizedAtUtc = now;
        season.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);

        foreach (var userId in season.Groups.SelectMany(g => g.Members).Select(m => m.UserId).Distinct().ToList())
        {
            await _notifications.TryDispatchAsync(new NotificationDispatchRequest(
                userId, NotificationCategory.LeagueWeeklyResult, DedupeKey: $"league:{weekKey}"), ct);
        }

        return new LeagueSettlementSummaryDto(weekKey, AlreadyFinalized: false, groupsProcessed, membersFinalized, promotedCount, demotedCount);
    }

    public async Task<IReadOnlyList<LeagueSettlementSummaryDto>> SettleAllEndedSeasonsAsync(CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var endedWeekKeys = await _db.LeagueSeasons
            .AsNoTracking()
            .Where(s => !s.IsFinalized && s.EndsAtUtc <= now)
            .Select(s => s.WeekKey)
            .ToListAsync(ct);

        var summaries = new List<LeagueSettlementSummaryDto>(endedWeekKeys.Count);
        foreach (var wk in endedWeekKeys)
        {
            summaries.Add(await SettleWeekIdempotentAsync(wk, ct));
        }
        return summaries;
    }

    public async Task<IReadOnlyList<XpAnomalyFlagDto>> AdminGetAnomalyFlagsAsync(
        AnomalyFlagStatus? status = null,
        CancellationToken ct = default)
    {
        IQueryable<XpAnomalyFlag> query = _db.XpAnomalyFlags.AsNoTracking();
        if (status.HasValue) query = query.Where(f => f.Status == status.Value);

        var flags = await query.OrderByDescending(f => f.CreatedAt).Take(100).ToListAsync(ct);
        if (flags.Count == 0) return Array.Empty<XpAnomalyFlagDto>();

        var userIds = flags.Select(f => f.UserId).Distinct().ToList();
        var names = await _db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        var usernames = await _db.UserProfileCustomizations.AsNoTracking()
            .Where(c => userIds.Contains(c.UserId))
            .ToDictionaryAsync(c => c.UserId, c => c.Username, ct);

        return flags.Select(f => new XpAnomalyFlagDto(
            f.Id, f.UserId,
            names.GetValueOrDefault(f.UserId, "Học viên"),
            usernames.GetValueOrDefault(f.UserId, $"learner_{f.UserId.ToString("N")[..8]}"),
            f.WeekKey, f.XpInWindow, f.ThresholdXpPerHour, f.Reason, f.Status, f.CreatedAt)).ToList();
    }

    public async Task<Result<bool>> AdminReviewAnomalyFlagAsync(
        Guid adminUserId,
        Guid flagId,
        bool confirmDisqualify,
        CancellationToken ct = default)
    {
        var flag = await _db.XpAnomalyFlags.FirstOrDefaultAsync(f => f.Id == flagId, ct);
        if (flag is null)
        {
            return Result<bool>.Failure("FLAG_NOT_FOUND", "Không tìm thấy cảnh báo bất thường.");
        }

        var now = _clock.UtcNow;
        flag.Status = confirmDisqualify ? AnomalyFlagStatus.ConfirmedViolation : AnomalyFlagStatus.Dismissed;
        flag.ReviewedByAdminId = adminUserId;
        flag.ReviewedAtUtc = now;
        flag.MarkUpdated(now);

        if (confirmDisqualify)
        {
            // Loại khỏi giải đấu tuần tương ứng
            var season = await _db.LeagueSeasons.AsNoTracking()
                .FirstOrDefaultAsync(s => s.WeekKey == flag.WeekKey, ct);
            if (season is not null)
            {
                var member = await _db.LeagueMembers
                    .FirstOrDefaultAsync(m => m.LeagueSeasonId == season.Id && m.UserId == flag.UserId, ct);
                if (member is not null)
                {
                    member.IsDisqualified = true;
                    member.Outcome = LeagueOutcome.Disqualified;
                    member.RewardCoins = 0;
                    member.RewardGems = 0;
                    member.MarkUpdated(now);
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        return Result<bool>.Success(confirmDisqualify);
    }

    private async Task<(LeagueSeason Season, LeagueMember Member, LeagueGroup Group)> EnsureMemberInCurrentSeasonAsync(
        Guid userId,
        DateTime now,
        CancellationToken ct)
    {
        string weekKey = FriendEngagementPolicy.GetIsoWeekKey(now);
        var season = await _db.LeagueSeasons.FirstOrDefaultAsync(s => s.WeekKey == weekKey, ct);

        if (season is null)
        {
            int isoYear = ISOWeek.GetYear(now);
            int isoWeek = ISOWeek.GetWeekOfYear(now);
            var startUtc = DateTime.SpecifyKind(ISOWeek.ToDateTime(isoYear, isoWeek, DayOfWeek.Monday), DateTimeKind.Utc);
            season = new LeagueSeason
            {
                WeekKey = weekKey,
                StartsAtUtc = startUtc,
                EndsAtUtc = startUtc.AddDays(7),
                IsFinalized = false,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.LeagueSeasons.Add(season);
            await _db.SaveChangesAsync(ct);
        }

        var existingMember = await _db.LeagueMembers
            .Include(m => m.Group)
            .FirstOrDefaultAsync(m => m.LeagueSeasonId == season.Id && m.UserId == userId, ct);

        if (existingMember is not null && existingMember.Group is not null)
        {
            return (season, existingMember, existingMember.Group);
        }

        // Chốt lười: người đầu tiên vào mùa mới chốt luôn các tuần đã kết thúc, phòng khi việc định kỳ chưa chạy.
        // Phải làm trước khi xếp hạng khởi đầu, nếu không người vừa thăng hạng sẽ bị xếp lại hạng cũ.
        await SettleAllEndedSeasonsAsync(ct);

        // Xác định hạng khởi đầu từ mùa gần nhất đã chốt (mặc định Đồng)
        var lastSettledTier = await _db.LeagueMembers
            .AsNoTracking()
            .Where(m => m.UserId == userId && m.LeagueSeasonId != season.Id && m.NextTier != null)
            .OrderByDescending(m => m.UpdatedAt)
            .Select(m => m.NextTier)
            .FirstOrDefaultAsync(ct);

        LeagueTier tier = lastSettledTier ?? LeagueTier.Bronze;

        // Tìm bảng đấu chưa đầy 30 người cùng hạng
        var group = await _db.LeagueGroups
            .Where(g => g.LeagueSeasonId == season.Id && g.Tier == tier && g.MemberCount < LeagueRulesEngine.MaxGroupSize)
            .OrderBy(g => g.GroupNumber)
            .FirstOrDefaultAsync(ct);

        if (group is null)
        {
            int maxNum = await _db.LeagueGroups
                .AsNoTracking()
                .Where(g => g.LeagueSeasonId == season.Id && g.Tier == tier)
                .MaxAsync(g => (int?)g.GroupNumber, ct) ?? 0;

            group = new LeagueGroup
            {
                LeagueSeasonId = season.Id,
                Tier = tier,
                GroupNumber = maxNum + 1,
                MemberCount = 0,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.LeagueGroups.Add(group);
            await _db.SaveChangesAsync(ct);
        }

        var member = new LeagueMember
        {
            LeagueSeasonId = season.Id,
            LeagueGroupId = group.Id,
            UserId = userId,
            Tier = tier,
            WeeklyXp = 0,
            Outcome = LeagueOutcome.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };

        group.MemberCount += 1;
        group.MarkUpdated(now);
        _db.LeagueMembers.Add(member);
        await _db.SaveChangesAsync(ct);

        return (season, member, group);
    }

    private async Task<IReadOnlyList<ScopedLeaderboardEntryDto>> BuildScopedEntriesAsync(
        Guid currentUserId,
        List<(Guid UserId, int Xp, int Streak)> rows,
        CancellationToken ct)
    {
        if (rows.Count == 0) return Array.Empty<ScopedLeaderboardEntryDto>();

        var ids = rows.Select(r => r.UserId).Distinct().ToList();
        var names = await _db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var custs = await _db.UserProfileCustomizations.AsNoTracking()
            .Where(c => ids.Contains(c.UserId))
            .ToDictionaryAsync(c => c.UserId, ct);

        var list = new List<ScopedLeaderboardEntryDto>(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            custs.TryGetValue(r.UserId, out var cust);
            bool showStreak = r.UserId == currentUserId || (cust?.ShowStreakOnProfile ?? true);

            list.Add(new ScopedLeaderboardEntryDto(
                Rank: i + 1,
                UserId: r.UserId,
                DisplayName: names.GetValueOrDefault(r.UserId, "Học viên"),
                Username: cust?.Username ?? $"learner_{r.UserId.ToString("N")[..8]}",
                Xp: r.Xp,
                CurrentStreak: showStreak ? r.Streak : null,
                IsCurrentUser: r.UserId == currentUserId));
        }
        return list;
    }
}
