using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Plans;

/// <summary>Cách nối hạn, đổi gói và thu hồi. Thuần tính toán để test được từng trường hợp.</summary>
public static class PlanMath
{
    public static bool IsLive(PlanPeriod p, DateTime now) => p.RevokedAtUtc is null && p.EndsAtUtc > now;

    public static PlanPeriod? Current(IEnumerable<PlanPeriod> periods, DateTime now) =>
        periods.Where(p => IsLive(p, now) && p.StartsAtUtc <= now).OrderByDescending(p => p.Tier).ThenByDescending(p => p.EndsAtUtc).FirstOrDefault();

    /// <summary>Hết hạn thật sự: cộng cả những khoảng nối tiếp cùng gói.</summary>
    public static DateTime? EndOfRun(IEnumerable<PlanPeriod> periods, DateTime now)
    {
        var list = periods.ToList();
        if (Current(list, now) is not { } current) return null;
        var end = current.EndsAtUtc;
        foreach (var next in list.Where(p => IsLive(p, now) && p.Tier == current.Tier && p.StartsAtUtc > now).OrderBy(p => p.StartsAtUtc))
        {
            if (next.StartsAtUtc <= end.AddMinutes(1) && next.EndsAtUtc > end) end = next.EndsAtUtc;
        }

        return end;
    }

    /// <summary>
    /// Đổi phần Pro còn lại sang Max theo giá mỗi ngày của gói tháng: số ngày Pro × (giá Pro ÷ giá Max).
    /// 20 ngày Pro giá 49.000 đổi được 20 × 49 ÷ 99 ≈ 9,9 ngày Max.
    /// </summary>
    public static TimeSpan Convert(TimeSpan proLeft, int proMonthlyVnd, int maxMonthlyVnd)
    {
        if (proLeft <= TimeSpan.Zero || proMonthlyVnd <= 0 || maxMonthlyVnd <= 0) return TimeSpan.Zero;
        double ratio = Math.Min(1, (double)proMonthlyVnd / maxMonthlyVnd);
        return TimeSpan.FromMinutes(Math.Floor(proLeft.TotalMinutes * ratio));
    }

    /// <summary>
    /// Xếp thêm một khoảng mới. Cùng gói hoặc gói thấp hơn thì nối vào cuối; Max mua khi đang có Pro thì bắt đầu ngay
    /// và phần Pro chưa dùng thành một khoảng Max nối phía sau. Sửa trực tiếp các khoảng cũ, trả về các khoảng cần thêm.
    /// </summary>
    public static IReadOnlyList<PlanPeriod> Add(IReadOnlyList<PlanPeriod> existing, PlanPeriod added, TimeSpan length, DateTime now,
        int proMonthlyVnd, int maxMonthlyVnd)
    {
        var live = existing.Where(p => IsLive(p, now)).ToList();
        var result = new List<PlanPeriod> { added };
        // Max luôn đứng trước Pro trong hàng chờ
        var ahead = live.Where(p => p.Tier >= added.Tier).ToList();
        added.StartsAtUtc = ahead.Count == 0 ? now : ahead.Max(p => p.EndsAtUtc);
        added.EndsAtUtc = added.StartsAtUtc + length;

        var lower = live.Where(p => p.Tier < added.Tier).ToList();
        if (lower.Count == 0) return result;
        var left = TimeSpan.Zero;
        foreach (var p in lower)
        {
            left += p.EndsAtUtc - (p.StartsAtUtc > now ? p.StartsAtUtc : now);
            p.RevokedAtUtc = now;
            p.MarkUpdated(now);
            p.Note = "Đổi sang Max";
        }

        var converted = Convert(left, proMonthlyVnd, maxMonthlyVnd);
        if (converted > TimeSpan.Zero)
        {
            result.Add(new PlanPeriod
            {
                UserId = added.UserId, Tier = added.Tier, Source = PlanSource.Conversion,
                StartsAtUtc = added.EndsAtUtc, EndsAtUtc = added.EndsAtUtc + converted,
                IdempotencyKey = $"{added.IdempotencyKey}:doi", Note = "Phần Pro còn lại", CreatedAt = now, UpdatedAt = now
            });
        }

        return result;
    }

    /// <summary>
    /// Thu hồi phần chưa dùng của một khoảng, các khoảng phía sau dồn lên lấp chỗ trống nên không ai mất thứ họ không hoàn tiền.
    /// Trả về phần chưa dùng, tính theo tỉ lệ từ 0 đến 1.
    /// </summary>
    public static double Revoke(IReadOnlyList<PlanPeriod> all, PlanPeriod target, DateTime now, string note)
    {
        if (!IsLive(target, now)) return 0;
        var from = target.StartsAtUtc > now ? target.StartsAtUtc : now;
        var unused = target.EndsAtUtc - from;
        double share = unused / (target.EndsAtUtc - target.StartsAtUtc);
        foreach (var later in all.Where(p => p != target && IsLive(p, now) && p.StartsAtUtc >= target.EndsAtUtc))
        {
            later.StartsAtUtc -= unused;
            later.EndsAtUtc -= unused;
            later.MarkUpdated(now);
        }

        target.RevokedAtUtc = now;
        target.Note = note;
        target.MarkUpdated(now);
        return Math.Clamp(share, 0, 1);
    }
}
