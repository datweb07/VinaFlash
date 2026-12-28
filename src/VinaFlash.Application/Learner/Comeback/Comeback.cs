using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner.Teach;
using VinaFlash.Application.Services;

namespace VinaFlash.Application.Learner.Comeback;

/// <summary>Đã đón ở lần nghỉ nào: ngày học cuối trước lần nghỉ đó. Mỗi lần nghỉ chỉ đón một lần.</summary>
public sealed record ComebackMark(string LastStudy);

public static class ComebackPlan
{
    public const int AwayDays = 7, Questions = 10, LeastWords = 4, PerDay = 20;

    public static bool IsAway(DateOnly? lastStudy, DateOnly today) => lastStudy is { } last && today.DayNumber - last.DayNumber >= AwayDays;

    /// <summary>
    /// Chia thẻ dồn ứ thành mỗi ngày tối đa <see cref="PerDay"/> thẻ. Thẻ quá hạn lâu nhất đi trước, không thẻ nào bị kéo sớm lên.
    /// </summary>
    /// <returns>Chỉ những thẻ phải dời.</returns>
    public static IReadOnlyDictionary<Guid, DateTime> Spread(IEnumerable<(Guid Id, DateTime Due)> cards, DateTime now)
    {
        var used = new Dictionary<int, int>();
        var moved = new Dictionary<Guid, DateTime>();
        int first = 0;
        foreach (var (id, due) in cards.OrderBy(c => c.Due))
        {
            int own = Math.Max(0, (int)Math.Floor((due - now).TotalDays));
            int day = Math.Max(first, own);
            while (used.GetValueOrDefault(day) >= PerDay) day++;
            used[day] = used.GetValueOrDefault(day) + 1;
            while (used.GetValueOrDefault(first) >= PerDay) first++;
            if (day > own) moved[id] = now.AddDays(day);
        }

        return moved;
    }
}

public sealed class ComebackService(WordBank bank, ILocalLearningRepository learning, IReviewLogRepository logs, ILearnerStore store, IDateTimeProvider clock, IXpStreakCalculator days)
{
    private const string Key = "comeback";

    private DateOnly Today => days.ResolveLocalDate(clock.UtcNow, "Asia/Ho_Chi_Minh");

    /// <summary>Đang là lần mở đầu tiên sau ít nhất bảy ngày nghỉ, và có đủ từ để hỏi.</summary>
    public async Task<bool> ShouldWelcomeAsync(CancellationToken ct = default)
    {
        var last = (await learning.GetProfileStatsAsync(ct).ConfigureAwait(false)).LastStudyDateLocal;
        if (!ComebackPlan.IsAway(last, Today)) return false;
        if ((await store.GetAsync<ComebackMark>(LearnerKinds.Progress, Key, ct).ConfigureAwait(false))?.LastStudy == last!.Value.ToString("yyyy-MM-dd")) return false;
        // Ôn thẻ mà không học bài cũng là đang học
        if ((await logs.GetByDateRangeAsync(clock.UtcNow.AddDays(-ComebackPlan.AwayDays), clock.UtcNow, ct).ConfigureAwait(false)).Count > 0) return false;
        return (await QuestionsAsync(ct).ConfigureAwait(false)).Count >= ComebackPlan.LeastWords;
    }

    public async Task<IReadOnlyList<MeaningTurn>> QuestionsAsync(CancellationToken ct = default) =>
        TeachPlanner.Exam(await bank.LoadAsync(ct).ConfigureAwait(false), Today.DayNumber, ComebackPlan.Questions);

    /// <summary>Ghi là đã đón và giãn lịch ôn. Làm ngay khi mở, để người bỏ qua cũng không bị dồn thẻ.</summary>
    public async Task<int> OpenAsync(CancellationToken ct = default)
    {
        if ((await learning.GetProfileStatsAsync(ct).ConfigureAwait(false)).LastStudyDateLocal is { } last)
            await store.SaveAsync(LearnerKinds.Progress, Key, new ComebackMark(last.ToString("yyyy-MM-dd")), ct).ConfigureAwait(false);
        await store.CountAsync(LearnerFeatures.Comeback, ct: ct).ConfigureAwait(false);
        var due = (await bank.AllCardsAsync(ct).ConfigureAwait(false)).Where(c => c.NextReviewAt is not null).Select(c => (c.Id, c.NextReviewAt!.Value));
        var moved = ComebackPlan.Spread(due, clock.UtcNow);
        await bank.RescheduleAsync(moved, ct).ConfigureAwait(false);
        return moved.Count;
    }

    public Task AnswerAsync(MeaningTurn turn, bool right, CancellationToken ct = default) => bank.ReviewAsync(turn.Word.CardId, right, ct);

    public Task FinishAsync(CancellationToken ct = default) => store.CountAsync(LearnerFeatures.Comeback, finished: true, ct);
}
