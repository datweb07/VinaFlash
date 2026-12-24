using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class ComplianceService : IComplianceService
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;

    public ComplianceService(AppDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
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
        record.AiTutorConsentGranted = !record.IsUnder16 && request.AiTutorConsentGranted;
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
                user.LastActiveAt
            },
            ProfileStats: stats is null ? null : new
            {
                stats.TotalXp,
                stats.CurrentStreak,
                stats.LongestStreak,
                stats.DailyGoalXp,
                stats.TimeZoneId
            },
            Wallet: wallet is null ? null : new
            {
                wallet.Coins,
                wallet.Gems
            },
            Consents: MapStatus(compliance),
            RecentActivitiesCount: recentActivities,
            RecentTransactionsCount: recentTxs,
            FriendshipsCount: friendships,
            PrivacyNoteVi: "Bản xuất này không bao gồm mật khẩu băm, khóa bảo mật hoặc bản ghi âm giọng nói.");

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
    {
        var now = _clock.UtcNow;
        var dueRecords = await _db.UserPrivacyCompliances
            .Where(c => c.ScheduledAnonymizationAtUtc != null &&
                        c.ScheduledAnonymizationAtUtc <= now &&
                        c.AnonymizedAtUtc == null)
            .ToListAsync(ct);

        int processed = 0;
        foreach (var record in dueRecords)
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == record.UserId, ct);
            if (user is not null)
            {
                string anonId = user.Id.ToString("N")[..10];
                user.Email = $"deleted_{anonId}@anon.vinaflash.local";
                user.NormalizedEmail = user.Email.ToUpperInvariant();
                user.UserName = user.Email;
                user.NormalizedUserName = user.UserName.ToUpperInvariant();
                user.DisplayName = "Tài khoản đã xóa";
                user.LockoutEnabled = true;
                user.LockoutEnd = DateTimeOffset.MaxValue;
                user.IsLocked = true;
            }

            // Ẩn toàn bộ sự kiện Feed, bạn bè, theo dõi, thiết bị & refresh token
            var events = await _db.ActivityEvents.Where(e => e.UserId == record.UserId).ToListAsync(ct);
            foreach (var ev in events) ev.SoftDelete(now);

            var friendships = await _db.Friendships
                .Where(f => f.UserAId == record.UserId || f.UserBId == record.UserId)
                .ToListAsync(ct);
            foreach (var f in friendships) f.SoftDelete(now);

            var follows = await _db.Follows
                .Where(f => f.FollowerId == record.UserId || f.FolloweeId == record.UserId)
                .ToListAsync(ct);
            foreach (var f in follows) f.SoftDelete(now);

            var tokens = await _db.UserDeviceTokens.Where(t => t.UserId == record.UserId).ToListAsync(ct);
            foreach (var t in tokens)
            {
                t.IsActive = false;
                t.SoftDelete(now);
            }

            var refreshTokens = await _db.RefreshTokens
                .Where(rt => rt.UserId == record.UserId && rt.RevokedAt == null)
                .ToListAsync(ct);
            foreach (var rt in refreshTokens) rt.RevokedAt = now;

            record.AnonymizedAtUtc = now;
            record.MarkUpdated(now);
            processed++;
        }

        if (processed > 0)
        {
            await _db.SaveChangesAsync(ct);
        }

        return processed;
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

    private static PrivacyComplianceStatusDto MapStatus(UserPrivacyCompliance r) =>
        new(
            BirthYear: r.BirthYear,
            IsUnder16: r.IsUnder16,
            SocialAndAiRestrictedByAge: r.IsUnder16,
            PolicyVersionAccepted: r.PolicyVersionAccepted,
            CurrentPolicyVersion: PrivacyAndModerationPolicy.CurrentPolicyVersion,
            PolicyAcceptedAtUtc: r.PolicyAcceptedAtUtc,
            MicrophoneConsentGranted: r.MicrophoneConsentGranted,
            AiTutorConsentGranted: r.AiTutorConsentGranted,
            AnalyticsConsentGranted: r.AnalyticsConsentGranted,
            DeletionRequestedAtUtc: r.DeletionRequestedAtUtc,
            ScheduledAnonymizationAtUtc: r.ScheduledAnonymizationAtUtc,
            DeletionGraceDays: PrivacyAndModerationPolicy.DefaultDeletionGraceDays,
            MonetizationStatus: PrivacyAndModerationPolicy.MonetizationStatusNote);
}
