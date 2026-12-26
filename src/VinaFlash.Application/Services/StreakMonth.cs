namespace VinaFlash.Application.Services;

/// <summary>Các mốc chuỗi ngày hiển thị ở màn Chuỗi ngày.</summary>
public static class StreakMonth
{
    public static readonly IReadOnlyList<int> Milestones = [3, 7, 14, 30, 50, 100, 365];

    /// <summary>Mốc kế tiếp phải với tới. Qua hết các mốc thì mục tiêu là tròn thêm một năm nữa.</summary>
    public static int NextGoal(int streak)
    {
        foreach (int goal in Milestones)
        {
            if (goal > streak) return goal;
        }

        int year = Milestones[^1];
        return (streak / year + 1) * year;
    }
}

/// <summary>Chỉ tải lại trang chủ khi mở app hoặc khi số liệu đã cũ hơn 5 phút (mục 9.1).</summary>
public static class HomeRefreshPolicy
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(5);

    public static bool IsStale(DateTime? fetchedAtUtc, DateTime nowUtc) =>
        fetchedAtUtc is not { } fetched || nowUtc - fetched >= MaxAge || fetched > nowUtc;
}

/// <summary>Chọn "Từ của ngày": mọi người thấy cùng một từ trong ngày, mở lại không đổi.</summary>
public static class WordOfDay
{
    public static T? Pick<T>(IEnumerable<T> words, Func<T, string> key, DateOnly day) where T : class
    {
        var list = words
            .Where(w => !string.IsNullOrWhiteSpace(key(w)))
            .DistinctBy(w => key(w).Trim().ToLowerInvariant())
            .OrderBy(w => key(w), StringComparer.OrdinalIgnoreCase)
            .ToList();
        return list.Count == 0 ? null : list[day.DayNumber % list.Count];
    }
}
