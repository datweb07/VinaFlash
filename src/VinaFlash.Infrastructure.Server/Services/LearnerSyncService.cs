using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed record FeatureUseRow(string Feature, int People, int Finishers, int Returning, int Opened, int Finished);

public interface ILearnerSyncService
{
    Task<LearnerSyncResponse> SyncAsync(Guid userId, LearnerSyncRequest request, CancellationToken ct = default);

    /// <summary>Số liệu cho trang quản trị trong số ngày gần đây.</summary>
    Task<IReadOnlyList<FeatureUseRow>> UsageAsync(int days, CancellationToken ct = default);
}

public sealed class LearnerSyncService(AppDbContext db, IDateTimeProvider clock) : ILearnerSyncService
{
    private const int MaxPerUser = 5000;

    public async Task<LearnerSyncResponse> SyncAsync(Guid userId, LearnerSyncRequest request, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        // Cùng một mục gửi hai lần trong một lượt thì lấy bản mới nhất
        var incoming = (request.Items ?? []).Where(i => i.IsValid()).Take(LearnerSyncRequest.MaxItems)
            .GroupBy(i => (i.Kind, i.Key)).Select(g => g.MaxBy(i => i.UpdatedAt)!).ToList();
        if (incoming.Count > 0)
        {
            var keys = incoming.Select(i => i.Key).Distinct().ToList();
            var existing = (await db.LearnerItems.Where(i => i.UserId == userId && keys.Contains(i.Key)).ToListAsync(ct)).ToDictionary(i => (i.Kind, i.Key));
            int count = await db.LearnerItems.CountAsync(i => i.UserId == userId, ct);
            foreach (var item in incoming)
            {
                // Đồng hồ máy người học chạy trước thì không được thắng mãi mãi
                var updated = item.UpdatedAt.ToUniversalTime();
                if (updated > now) updated = now;
                if (!existing.TryGetValue((item.Kind, item.Key), out var row))
                {
                    if (++count > MaxPerUser) continue;
                    db.LearnerItems.Add(row = new LearnerItem { UserId = userId, Kind = item.Kind, Key = item.Key });
                }
                else if (updated <= row.UpdatedAt)
                {
                    continue;
                }

                (row.Json, row.UpdatedAt, row.ReceivedAt, row.IsDeleted) = (item.IsDeleted ? "{}" : item.Json, updated, now, item.IsDeleted);
            }
        }

        await CountAsync(userId, request.Uses ?? [], DateOnly.FromDateTime(now), ct);
        await db.SaveChangesAsync(ct);

        var since = request.SinceUtc?.ToUniversalTime();
        var rows = await db.LearnerItems.AsNoTracking().Where(i => i.UserId == userId && (since == null || i.ReceivedAt > since))
            .OrderBy(i => i.ReceivedAt).ThenBy(i => i.Kind).ThenBy(i => i.Key).Take(MaxPerUser).ToListAsync(ct);
        return new LearnerSyncResponse(now, rows.Select(i => new LearnerItemDto(i.Kind, i.Key, i.Json, i.UpdatedAt, i.IsDeleted)).ToList());
    }

    private async Task CountAsync(Guid userId, IReadOnlyList<FeatureUseDto> uses, DateOnly today, CancellationToken ct)
    {
        var known = uses.Where(u => LearnerFeatures.All.Contains(u.Feature) && u.Day <= today.AddDays(1) && u.Day >= today.AddDays(-60)).Take(200)
            .GroupBy(u => (u.Feature, u.Day)).ToList();
        if (known.Count == 0) return;
        // Chỉ đếm người đã bật "Đồng ý phân tích cải thiện ứng dụng"; mặc định là tắt, dưới 16 tuổi không bật được
        if (!await db.UserPrivacyCompliances.AnyAsync(c => c.UserId == userId && c.AnalyticsConsentGranted, ct)) return;
        var days = known.Select(g => g.Key.Day).Distinct().ToList();
        var rows = (await db.FeatureUses.Where(u => u.UserId == userId && days.Contains(u.Day)).ToListAsync(ct)).ToDictionary(u => (u.Feature, u.Day));
        foreach (var group in known)
        {
            if (!rows.TryGetValue(group.Key, out var row)) db.FeatureUses.Add(row = new FeatureUse { UserId = userId, Feature = group.Key.Feature, Day = group.Key.Day });
            // App gửi phần tăng thêm từ lần gửi trước, nên hai máy cộng vào nhau
            row.Opened = Math.Min(1000, row.Opened + group.Sum(u => Math.Clamp(u.Opened, 0, 100)));
            row.Finished = Math.Min(1000, row.Finished + group.Sum(u => Math.Clamp(u.Finished, 0, 100)));
        }
    }

    public async Task<IReadOnlyList<FeatureUseRow>> UsageAsync(int days, CancellationToken ct = default)
    {
        var from = DateOnly.FromDateTime(clock.UtcNow).AddDays(-Math.Clamp(days, 1, 60));
        var rows = await db.FeatureUses.AsNoTracking().Where(u => u.Day >= from).ToListAsync(ct);
        return LearnerFeatures.All.Select(feature =>
        {
            var mine = rows.Where(r => r.Feature == feature).ToList();
            int returning = mine.GroupBy(r => r.UserId).Count(g =>
            {
                var used = g.Select(r => r.Day.DayNumber).Order().ToList();
                return used.Zip(used.Skip(1)).Any(p => p.Second - p.First <= 7);
            });
            return new FeatureUseRow(feature, mine.Select(r => r.UserId).Distinct().Count(), mine.Where(r => r.Finished > 0).Select(r => r.UserId).Distinct().Count(),
                returning, mine.Sum(r => r.Opened), mine.Sum(r => r.Finished));
        }).ToList();
    }
}
