using VinaFlash.Application.DTOs;
using VinaFlash.Application.Quests;
using VinaFlash.Application.Services;

namespace VinaFlash.Application.Effects;

/// <summary>Một màn trong chuỗi kết quả sau bài học.</summary>
public abstract record ResultScreen;

/// <summary>Màn 1: XP, độ chính xác, thời gian; xu và kim cương của bài nằm luôn ở đây.</summary>
public sealed record SummaryScreen(int Xp, double AccuracyPercent, int Seconds, int Coins = 0, int Gems = 0, bool IsProvisional = true, int Energy = 0, int Fixed = 0) : ResultScreen
{
    public bool IsPerfect => AccuracyPercent >= 100;
}

public sealed record ResultDay(DateOnly Date, bool Studied, bool Frozen, bool IsToday);

/// <summary>Màn 2: chuỗi ngày tăng, kèm mốc hoặc khiên cứu chuỗi nếu có.</summary>
public sealed record StreakScreen(int From, int To, IReadOnlyList<ResultDay> Week, int? Milestone = null, bool FreezeUsed = false) : ResultScreen;

/// <summary>Một thanh chạy từ giá trị cũ sang giá trị mới. <paramref name="QuestId"/> null là mục tiêu XP trong ngày.</summary>
public sealed record QuestStep(Guid? QuestId, string? Title, int From, int To, int Target, bool CanClaim = false)
{
    public bool JustCompleted => From < Target && To >= Target;
}

/// <summary>Màn 3: nhiệm vụ vừa tiến thêm.</summary>
public sealed record QuestScreen(IReadOnlyList<QuestStep> Steps) : ResultScreen;

public sealed record ResultBadge(string Code, string Title, string Description);
public sealed record ResultEvent(string Name, int Earned, string Currency, string? CurrencyCode = null);

/// <summary>Màn 4: huy hiệu và vật phẩm sự kiện, gộp chung một màn.</summary>
public sealed record HonorScreen(IReadOnlyList<ResultBadge> Badges, ResultEvent? Event) : ResultScreen;

/// <summary>Mọi thứ bài học vừa mang lại, gồm phần tính ngay trên máy và phần máy chủ trả về (nếu kịp).</summary>
public sealed record LessonOutcome
{
    public required int Xp { get; init; }
    public required double AccuracyPercent { get; init; }
    public required int Seconds { get; init; }
    public int Coins { get; init; }
    public int Gems { get; init; }
    public int Energy { get; init; }

    /// <summary>Số câu sai đã sửa được ở phần làm lại.</summary>
    public int Fixed { get; init; }
    public bool IsProvisional { get; init; } = true;

    public DateOnly Today { get; init; }
    public bool IsFirstOfDay { get; init; }
    public int StreakBefore { get; init; }
    public int StreakAfter { get; init; }
    public bool FreezeUsed { get; init; }
    public IReadOnlyCollection<DateOnly> StudyDays { get; init; } = [];

    public int TodayXpBefore { get; init; }
    public int TodayXpAfter { get; init; }
    public int DailyGoalXp { get; init; }

    public IReadOnlyList<QuestProgressDto>? QuestsBefore { get; init; }
    public IReadOnlyList<QuestProgressDto>? QuestsAfter { get; init; }
    public IReadOnlyList<UnlockedAchievementDto> Badges { get; init; } = [];
    public ResultEvent? Event { get; init; }
}

public sealed record LessonResultPlan(SummaryScreen Summary, IReadOnlyList<ResultScreen> More);

/// <summary>Gom kết quả bài học thành tối đa bốn màn, mỗi việc xuất hiện đúng một lần.</summary>
public static class LessonResultPlanner
{
    public const int MaxQuests = 3;

    public static LessonResultPlan Build(LessonOutcome o)
    {
        var more = new List<ResultScreen>();
        if (o.IsFirstOfDay && o.StreakAfter > 0)
        {
            bool grew = o.StreakAfter > o.StreakBefore;
            int? milestone = grew && StreakMonth.Milestones.Contains(o.StreakAfter) ? o.StreakAfter : null;
            more.Add(new StreakScreen(grew ? o.StreakAfter - 1 : 0, o.StreakAfter, Week(o), milestone, o.FreezeUsed));
        }

        if (Quests(o) is { Count: > 0 } steps) more.Add(new QuestScreen(steps));

        var badges = o.Badges.DistinctBy(b => b.Code).Select(b => new ResultBadge(b.Code, b.Title, b.Description)).ToList();
        if (badges.Count > 0 || o.Event is not null) more.Add(new HonorScreen(badges, o.Event));

        return new(new SummaryScreen(o.Xp, o.AccuracyPercent, o.Seconds, o.Coins, o.Gems, o.IsProvisional, o.Energy, o.Fixed), more);
    }

    /// <summary>Bảy ngày của tuần này, thứ Hai trước.</summary>
    private static List<ResultDay> Week(LessonOutcome o)
    {
        var monday = o.Today.AddDays(-(((int)o.Today.DayOfWeek + 6) % 7));
        var saved = o.FreezeUsed ? o.Today.AddDays(-1) : (DateOnly?)null;
        return [.. Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).Select(day =>
            new ResultDay(day, day == o.Today || o.StudyDays.Contains(day), day == saved, day == o.Today))];
    }

    private static List<QuestStep> Quests(LessonOutcome o)
    {
        var steps = new List<QuestStep>();
        // Đọc được cả trước lẫn sau thì mới biết nhiệm vụ nào thật sự tiến thêm
        if (o.QuestsBefore is { } before && o.QuestsAfter is { } after)
        {
            steps.AddRange(after
                .Select(q => new QuestStep(q.QuestId, q.Title,
                    Math.Min(before.FirstOrDefault(b => b.QuestId == q.QuestId)?.CurrentValue ?? 0, q.TargetValue),
                    Math.Min(q.CurrentValue, q.TargetValue), q.TargetValue, q.CanClaim && !q.IsClaimed))
                .Where(s => s.To > s.From)
                .OrderByDescending(s => s.JustCompleted)
                .ThenByDescending(s => (double)s.To / Math.Max(1, s.Target)));
        }

        var goal = new QuestStep(null, null, Math.Min(o.TodayXpBefore, o.DailyGoalXp), Math.Min(o.TodayXpAfter, o.DailyGoalXp), o.DailyGoalXp);
        bool goalMoved = o.DailyGoalXp > 0 && goal.To > goal.From;
        // Vừa đạt mục tiêu ngày thì luôn được khoe; còn đang dở thì chỉ hiện khi không có nhiệm vụ nào khác
        if (goalMoved && (goal.JustCompleted || steps.Count == 0)) steps.Insert(0, goal);
        return [.. steps.Take(MaxQuests)];
    }
}

public enum ResultPhase { Idle, Playing, Waiting, Finished }

/// <summary>Màn hình phải diễn những gì. Đã bỏ qua thì tới thẳng khung cuối.</summary>
public interface IResultStage
{
    Task PlayAsync(ResultScreen screen, CancellationToken skip);

    /// <summary>Máy chủ trả lời sau khi màn 1 đã hiện: cập nhật số chính thức và xu.</summary>
    Task RefineAsync(SummaryScreen summary, CancellationToken skip);

    /// <summary>Diễn xong: hiện nút đi tiếp.</summary>
    void Settle(ResultScreen screen, bool isLast);

    Task LeaveAsync();
}

/// <summary>
/// Đi lần lượt qua các màn kết quả: chạm lần đầu nhảy tới khung cuối, chạm nút mới sang màn kế,
/// chạm dồn dập không nhảy cóc và không thoát hai lần.
/// </summary>
public sealed class LessonResultSequence(IResultStage stage)
{
    private CancellationTokenSource _skip = new();
    private IReadOnlyList<ResultScreen> _more = [];
    private int _next;

    public ResultPhase Phase { get; private set; } = ResultPhase.Idle;

    public async Task StartAsync(SummaryScreen provisional, Task<LessonResultPlan> plan)
    {
        if (Phase != ResultPhase.Idle) return;
        Phase = ResultPhase.Playing;
        _skip = new CancellationTokenSource();
        await stage.PlayAsync(provisional, _skip.Token);

        var (summary, more) = await plan;
        _more = more;
        if (summary != provisional) await stage.RefineAsync(summary, _skip.Token);
        Settle(summary);
    }

    /// <summary>Chạm vào chỗ trống khi đang diễn.</summary>
    public void Skip()
    {
        if (Phase == ResultPhase.Playing) _skip.Cancel();
    }

    /// <summary>Nút đi tiếp.</summary>
    public async Task ContinueAsync()
    {
        if (Phase != ResultPhase.Waiting) return;
        if (_next >= _more.Count)
        {
            Phase = ResultPhase.Finished;
            await stage.LeaveAsync();
            return;
        }

        Phase = ResultPhase.Playing;
        var screen = _more[_next++];
        _skip = new CancellationTokenSource();
        await stage.PlayAsync(screen, _skip.Token);
        Settle(screen);
    }

    private void Settle(ResultScreen screen)
    {
        Phase = ResultPhase.Waiting;
        stage.Settle(screen, _next >= _more.Count);
    }
}

/// <summary>Màn "khiên đã giữ chuỗi" chỉ hiện một lần cho mỗi lần dùng khiên.</summary>
public static class StreakFreezeNotice
{
    private const int RecentDays = 7;

    /// <summary>Ngày dùng khiên gần nhất chưa báo; quá một tuần thì thôi, khỏi làm phiền.</summary>
    public static DateOnly? Pending(IEnumerable<DateOnly> freezeDays, DateOnly? lastShown, DateOnly today)
    {
        var latest = freezeDays.Where(d => d <= today && d > today.AddDays(-RecentDays)).DefaultIfEmpty().Max();
        return latest == default || latest <= lastShown ? null : latest;
    }
}

/// <summary>Flashy đổi dáng theo mốc chuỗi; giữa hai mốc thì giữ dáng của mốc thấp hơn.</summary>
public static class StreakOutfit
{
    public static string For(int days) => days switch
    {
        >= 365 => "gold",
        >= 100 => "phoenix",
        >= 30 => "firewing",
        >= 7 => "firescarf",
        _ => ""
    };
}
