using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaFlash.Application.Common;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class ComplianceService : IComplianceService
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly IStreakService _streakService;
    private readonly IAccountStatusService _accountStatus;
    private readonly ILogger<ComplianceService> _logger;
    private readonly AiTutorOptions _ai;

    public ComplianceService(AppDbContext db, IDateTimeProvider clock,
        IStreakService streakService,
        IAccountStatusService accountStatus,
        ILogger<ComplianceService> logger,
        IOptions<AiTutorOptions> ai)
    {
        _ai = ai.Value;
        _db = db;
        _clock = clock;
        _streakService = streakService;
        _accountStatus = accountStatus;
        _logger = logger;
    }

    public PrivacyPolicyDocumentDto GetPolicyDocument()
        => PrivacyAndModerationPolicy.GetPolicyDocument();

    public async Task<PrivacyComplianceStatusDto> GetStatusAsync(Guid userId, CancellationToken ct = default)
    {
        var record = await GetOrCreateComplianceAsync(userId, ct);
        return MapStatus(record);
    }

    public async Task<Result<PrivacyComplianceStatusDto>> UpdateConsentsAndAgeGateAsync(
        Guid userId,
        UpdateConsentsRequest request,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var record = await GetOrCreateComplianceAsync(userId, ct);

        if (request.BirthYear.HasValue && (request.BirthYear.Value < 1920 || request.BirthYear.Value > today.Year))
        {
            return Result<PrivacyComplianceStatusDto>.Failure("INVALID_BIRTH_YEAR", "Năm sinh không hợp lệ.");
        }

        if (request.BirthYear.HasValue)
        {
            record.BirthYear = request.BirthYear.Value;
        }

        record.IsUnder16 = PrivacyAndModerationPolicy.EvaluateIsUnder16(record.BirthYear, today);

        if (request.AcceptCurrentPolicy)
        {
            record.PolicyVersionAccepted = PrivacyAndModerationPolicy.CurrentPolicyVersion;
            record.PolicyAcceptedAtUtc = now;
        }

        record.MicrophoneConsentGranted = request.MicrophoneConsentGranted;
        // Chính sách bảo vệ trẻ em dưới 16 tuổi (1a): tự động tắt AI Gia sư & Analytics và ép hồ sơ Riêng tư
        record.AiTutorConsentGranted = !record.IsUnder16 && !IsTooYoungForAi(record) && request.AiTutorConsentGranted;
        // App mới gửi kèm bản lời đã đọc. App cũ chỉ có trang Quyền riêng tư, nơi chính sách mới lấy từ máy chủ được hiện ra trước khi bấm đồng ý.
        if (!record.AiTutorConsentGranted) record.AiConsentVersion = null;
        else if (request.AiConsentVersion == PrivacyAndModerationPolicy.AiConsentVersion || request.AcceptCurrentPolicy) record.AiConsentVersion = PrivacyAndModerationPolicy.AiConsentVersion;
        record.AnalyticsConsentGranted = !record.IsUnder16 && request.AnalyticsConsentGranted;
        record.MarkUpdated(now);

        if (record.IsUnder16)
        {
            var profile = await _db.UserProfileCustomizations.FirstOrDefaultAsync(p => p.UserId == userId, ct);
            if (profile is not null)
            {
                profile.Visibility = ProfileVisibility.Private;
                profile.ShowStreakOnProfile = false;
                profile.ShowActivityOnFeed = false;
                profile.MarkUpdated(now);
            }
        }

        await _db.SaveChangesAsync(ct);
        return Result<PrivacyComplianceStatusDto>.Success(MapStatus(record));
    }

    public async Task<Result<UserDataExportDto>> ExportMyDataAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return Result<UserDataExportDto>.Failure("USER_NOT_FOUND", "Không tìm thấy tài khoản.");
        }

        var compliance = await GetOrCreateComplianceAsync(userId, ct);
        var stats = await _db.UserProfileStats.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
        var wallet = await _db.Wallets.AsNoTracking().FirstOrDefaultAsync(w => w.UserId == userId, ct);

        int recentActivities = await _db.DailyActivities.AsNoTracking().CountAsync(d => d.UserId == userId, ct);
        int recentTxs = await _db.WalletTransactions.AsNoTracking().CountAsync(t => t.UserId == userId, ct);
        int friendships = await _db.Friendships.AsNoTracking()
            .CountAsync(f => (f.UserAId == userId || f.UserBId == userId) && f.Status == FriendshipStatus.Accepted, ct);

        var export = new UserDataExportDto(
            ExportedAtUtc: _clock.UtcNow,
            PolicyVersion: PrivacyAndModerationPolicy.CurrentPolicyVersion,
            Account: new
            {
                user.Id,
                user.Email,
                user.DisplayName,
                user.CreatedAt,
                user.LastActiveAt,
                GoogleLinked = await _db.UserLogins.AsNoTracking().AnyAsync(l => l.UserId == userId, ct)
            },
            ProfileStats: stats is null ? null : new
            {
                stats.TotalXp,
                CurrentStreak = await _streakService.GetEffectiveAsync(stats, ct),
                stats.LongestStreak,
                stats.DailyGoalXp,
                stats.TimeZoneId
            },
            Wallet: wallet is null ? null : new
            {
                wallet.Coins,
                wallet.Gems,
                TopUps = await _db.PaymentOrders.AsNoTracking().Where(o => o.UserId == userId)
                    .OrderByDescending(o => o.CreatedAt)
                    .Select(o => new { o.Code, o.PackageName, o.AmountVnd, o.Gems, Status = o.Status.ToString(), o.CreatedAt, o.PaidAtUtc })
                    .ToListAsync(ct),
                Energy = await _db.EnergyAccounts.AsNoTracking().Where(a => a.UserId == userId).Select(a => (int?)a.Balance).FirstOrDefaultAsync(ct),
                Plans = await _db.PlanPeriods.AsNoTracking().Where(p => p.UserId == userId).OrderByDescending(p => p.StartsAtUtc)
                    .Select(p => new { Tier = p.Tier.ToString(), Source = p.Source.ToString(), p.StartsAtUtc, p.EndsAtUtc, p.RevokedAtUtc })
                    .ToListAsync(ct)
            },
            Consents: MapStatus(compliance),
            RecentActivitiesCount: recentActivities,
            RecentTransactionsCount: recentTxs,
            FriendshipsCount: friendships,
            PrivacyNoteVi: "Bản xuất này không bao gồm mật khẩu băm, khóa bảo mật hoặc bản ghi âm giọng nói. Bản thu trong Hộp giọng nói chỉ nằm trên máy của bạn.",
            LearnerItems: await _db.LearnerItems.AsNoTracking().Where(i => i.UserId == userId && !i.IsDeleted).OrderBy(i => i.Kind).ThenBy(i => i.Key)
                .Select(i => new LearnerItemExportDto(i.Kind, i.Key, i.Json, i.UpdatedAt)).ToListAsync(ct),
            FeatureUses: await _db.FeatureUses.AsNoTracking().Where(u => u.UserId == userId).OrderBy(u => u.Day)
                .Select(u => new FeatureUseDto(u.Feature, u.Day, u.Opened, u.Finished)).ToListAsync(ct),
            BongMemories: await _db.AiMemories.AsNoTracking().Where(m => m.UserId == userId).OrderBy(m => m.CreatedAtUtc).Select(m => m.Text).ToListAsync(ct));

        return Result<UserDataExportDto>.Success(export);
    }

    public async Task<Result<PrivacyComplianceStatusDto>> RequestAccountDeletionAsync(
        Guid userId,
        RequestAccountDeletionRequest request,
        CancellationToken ct = default)
    {
        if (!string.Equals(request.ConfirmPhrase?.Trim(), PrivacyAndModerationPolicy.RequiredDeletionConfirmPhrase, StringComparison.OrdinalIgnoreCase))
        {
            return Result<PrivacyComplianceStatusDto>.Failure(
                "CONFIRM_PHRASE_MISMATCH",
                $"Vui lòng nhập chính xác cụm từ \"{PrivacyAndModerationPolicy.RequiredDeletionConfirmPhrase}\" để xác nhận yêu cầu xóa tài khoản.");
        }

        var now = _clock.UtcNow;
        var record = await GetOrCreateComplianceAsync(userId, ct);
        record.DeletionRequestedAtUtc = now;
        record.ScheduledAnonymizationAtUtc = now.AddDays(PrivacyAndModerationPolicy.DefaultDeletionGraceDays);
        record.DeletionReason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        record.MarkUpdated(now);

        // Vô hiệu hóa ngay thiết bị nhận thông báo để không làm phiền trong thời gian chờ xóa
        var deviceTokens = await _db.UserDeviceTokens
            .Where(t => t.UserId == userId && t.IsActive)
            .ToListAsync(ct);
        foreach (var token in deviceTokens)
        {
            token.IsActive = false;
            token.MarkUpdated(now);
        }

        await _db.SaveChangesAsync(ct);
        return Result<PrivacyComplianceStatusDto>.Success(MapStatus(record));
    }

    public async Task<Result<PrivacyComplianceStatusDto>> CancelAccountDeletionAsync(Guid userId, CancellationToken ct = default)
    {
        var record = await GetOrCreateComplianceAsync(userId, ct);
        if (record.AnonymizedAtUtc.HasValue)
        {
            return Result<PrivacyComplianceStatusDto>.Failure("ALREADY_ANONYMIZED", "Tài khoản này đã được ẩn danh vĩnh viễn.");
        }

        record.DeletionRequestedAtUtc = null;
        record.ScheduledAnonymizationAtUtc = null;
        record.DeletionReason = null;
        record.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);

        return Result<PrivacyComplianceStatusDto>.Success(MapStatus(record));
    }

    public async Task<int> ProcessDueAccountAnonymizationsAsync(CancellationToken ct = default)
        => (await AnonymizeDueAccountsAsync(ct)).Succeeded;

    public async Task<AnonymizationResult> AnonymizeDueAccountsAsync(CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var dueUserIds = await _db.UserPrivacyCompliances.AsNoTracking()
            .Where(c => c.ScheduledAnonymizationAtUtc != null &&
                        c.ScheduledAnonymizationAtUtc <= now &&
                        c.AnonymizedAtUtc == null)
            .OrderBy(c => c.ScheduledAnonymizationAtUtc)
            .Select(c => c.UserId)
            .ToListAsync(ct);

        int succeeded = 0;
        int failed = 0;
        foreach (var userId in dueUserIds)
        {
            try
            {
                await AnonymizeAccountAsync(userId, now, ct);
                _accountStatus.Invalidate(userId);
                succeeded++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Một tài khoản lỗi không được cản những người khác. Lần chạy sau sẽ thử lại.
                _logger.LogError(ex, "Không xóa được dữ liệu của tài khoản {UserId}.", userId);
                failed++;
            }
        }

        _db.ChangeTracker.Clear();
        return new AnonymizationResult(succeeded, failed);
    }

    /// <summary>
    /// Xóa mọi thứ định danh được người dùng hoặc do họ tự viết. Giữ lại sổ cái ví, điểm và lịch sử làm bài
    /// (đã không còn gắn với ai) để số liệu và kết quả giải đấu của người khác không bị sai.
    /// </summary>
    private async Task AnonymizeAccountAsync(Guid userId, DateTime now, CancellationToken ct)
    {
        await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            // 1. Nội dung người dùng tự viết và hội thoại (thẻ, tin nhắn bị xóa theo khóa ngoại)
            await _db.ReviewLogs.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.Decks.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.AiTutorSessions.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.AiTutorUsageLogs.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.AiMemories.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.AiReports.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);

            // 2. Hoạt động xã hội
            await _db.ActivityReactions.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.ActivityEvents.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.Friendships.IgnoreQueryFilters().Where(x => x.UserAId == userId || x.UserBId == userId).ExecuteDeleteAsync(ct);
            await _db.Follows.IgnoreQueryFilters().Where(x => x.FollowerId == userId || x.FolloweeId == userId).ExecuteDeleteAsync(ct);
            await _db.FriendStreaks.IgnoreQueryFilters().Where(x => x.UserAId == userId || x.UserBId == userId).ExecuteDeleteAsync(ct);
            await _db.UserReports.IgnoreQueryFilters().Where(x => x.ReporterUserId == userId || x.ReportedUserId == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Details, (string?)null), ct);

            // 3. Thiết bị, thông báo, phiên đăng nhập, sở thích cá nhân
            await _db.UserDeviceTokens.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.NotificationLogs.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.NotificationPreferences.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.PasswordResetCodes.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.RefreshTokens.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.UserAvatars.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.PlacementSkips.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.LearnerItems.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.FeatureUses.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.EnergyTransactions.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.EnergyAccounts.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.PlanUsages.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.UserLearningGoals.IgnoreQueryFilters().Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.UserClaims.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.UserLogins.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.UserTokens.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await _db.UserRoles.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);

            // Sổ tiền phải giữ, nhưng nội dung chuyển khoản thường kèm họ tên người gửi
            await _db.PaymentEvents.IgnoreQueryFilters()
                .Where(e => e.OrderId != null && _db.PaymentOrders.IgnoreQueryFilters().Any(o => o.Id == e.OrderId && o.UserId == userId))
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.Content, string.Empty), ct);

            // 4. Nhật ký quản trị là bằng chứng nên giữ, chỉ bỏ IP và nội dung có thể chứa tên, email của người này
            string userIdText = userId.ToString();
            await _db.AuditLogs.IgnoreQueryFilters().Where(x => x.ActorUserId == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IpAddress, (string?)null), ct);
            await _db.AuditLogs.IgnoreQueryFilters().Where(x => x.EntityId == userIdText)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.MetadataJson, (string?)null), ct);

            // 5. Hồ sơ và tài khoản
            string anonId = userId.ToString("N");
            var profile = await _db.UserProfileCustomizations.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.UserId == userId, ct);
            if (profile is not null)
            {
                profile.Username = $"deleted_{anonId}";
                profile.FriendCode = $"X{Convert.ToHexString(RandomNumberGenerator.GetBytes(7))}";
                profile.SelectedTitleCode = null;
                profile.ShowcasedAchievementIdsJson = "[]";
                profile.Visibility = ProfileVisibility.Private;
                profile.ShowStreakOnProfile = false;
                profile.ShowActivityOnFeed = false;
                profile.MarkUpdated(now);
            }

            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user is not null)
            {
                user.Email = $"deleted_{anonId}@anon.vinaflash.local";
                user.NormalizedEmail = user.Email.ToUpperInvariant();
                user.EmailConfirmed = false;
                user.UserName = user.Email;
                user.NormalizedUserName = user.NormalizedEmail;
                user.DisplayName = "Tài khoản đã xóa";
                user.PasswordHash = null;
                user.PhoneNumber = null;
                user.PhoneNumberConfirmed = false;
                user.SecurityStamp = Guid.NewGuid().ToString("N");
                user.LastActiveAt = null;
                user.LockoutEnabled = true;
                user.LockoutEnd = DateTimeOffset.MaxValue;
                user.IsLocked = true;
            }

            var record = await _db.UserPrivacyCompliances.FirstAsync(c => c.UserId == userId, ct);
            record.BirthYear = null;
            record.IsUnder16 = false;
            record.DeletionReason = null;
            record.MicrophoneConsentGranted = false;
            record.AiTutorConsentGranted = false;
            record.AiConsentVersion = null;
            record.AiMemoryOff = false;
            record.AnalyticsConsentGranted = false;
            record.AnonymizedAtUtc = now;
            record.MarkUpdated(now);

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    private async Task<UserPrivacyCompliance> GetOrCreateComplianceAsync(Guid userId, CancellationToken ct)
    {
        var record = await _db.UserPrivacyCompliances.FirstOrDefaultAsync(c => c.UserId == userId, ct);
        if (record is not null) return record;

        var now = _clock.UtcNow;
        record = new UserPrivacyCompliance
        {
            UserId = userId,
            PolicyVersionAccepted = string.Empty,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.UserPrivacyCompliances.Add(record);
        await _db.SaveChangesAsync(ct);
        return record;
    }

    private PrivacyComplianceStatusDto MapStatus(UserPrivacyCompliance r)
    {
        bool isUnder16 = PrivacyAndModerationPolicy.EvaluateIsUnder16(r.BirthYear, DateOnly.FromDateTime(_clock.UtcNow));
        return new(
            BirthYear: r.BirthYear,
            IsUnder16: isUnder16,
            SocialAndAiRestrictedByAge: isUnder16,
            PolicyVersionAccepted: r.PolicyVersionAccepted,
            CurrentPolicyVersion: PrivacyAndModerationPolicy.CurrentPolicyVersion,
            PolicyAcceptedAtUtc: r.PolicyAcceptedAtUtc,
            MicrophoneConsentGranted: r.MicrophoneConsentGranted,
            AiTutorConsentGranted: r.AiTutorConsentGranted && r.AiConsentVersion == PrivacyAndModerationPolicy.AiConsentVersion,
            AnalyticsConsentGranted: r.AnalyticsConsentGranted,
            DeletionRequestedAtUtc: r.DeletionRequestedAtUtc,
            ScheduledAnonymizationAtUtc: r.ScheduledAnonymizationAtUtc,
            DeletionGraceDays: PrivacyAndModerationPolicy.DefaultDeletionGraceDays,
            MonetizationStatus: PrivacyAndModerationPolicy.MonetizationStatusNote,
            AiMinimumAge: _ai.MinimumAge,
            AiTooYoung: IsTooYoungForAi(r));
    }

    private bool IsTooYoungForAi(UserPrivacyCompliance r) => AiAge.Of(r.BirthYear, _ai.MinimumAge, _clock.UtcNow) == AiAgeState.TooYoung;
}
