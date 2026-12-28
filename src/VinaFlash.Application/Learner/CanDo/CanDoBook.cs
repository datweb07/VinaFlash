using System.Globalization;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner.Events;
using VinaFlash.Application.Learner.Teach;
using VinaFlash.Application.Services;

namespace VinaFlash.Application.Learner.CanDo;

/// <param name="Lesson">Bài thứ mấy của khóa dạy việc này.</param>
/// <param name="Situation">Tình huống ở Chuyện thật sắp tới, rỗng nếu không có.</param>
public sealed record CanDoItem(string Id, string Title, int Lesson, string Situation, string Example);

/// <summary>None: chưa học tới. Learned: đã học. InApp: làm được trong app. InLife: đã dùng ngoài đời.</summary>
public enum CanDoLevel { None, Learned, InApp, InLife }

/// <summary>Người học tự ghi, không đổi lấy phần thưởng nào.</summary>
public sealed record CanDoRecord(bool InApp = false, List<string>? Uses = null)
{
    public int UseCount => Uses?.Count ?? 0;
}

public sealed record CanDoRow(CanDoItem Item, CanDoLevel Level, int Uses);

public static class CanDoList
{
    public static readonly IReadOnlyList<CanDoItem> All = TeachContent.Rows("cando.txt", 5)
        .Select(p => new CanDoItem(p[0], p[1], TeachContent.Ordinal(p[2]), p[3], p[4])).ToList();

    public static CanDoItem? Find(string? id) => All.FirstOrDefault(i => i.Id == id);

    public static CanDoLevel LevelOf(CanDoItem item, CanDoRecord? record, int lessonsReached, IReadOnlySet<string> rehearsed) =>
        record?.UseCount > 0 ? CanDoLevel.InLife
        : record?.InApp == true || (item.Situation.Length > 0 && rehearsed.Contains(item.Situation)) ? CanDoLevel.InApp
        : item.Lesson <= lessonsReached ? CanDoLevel.Learned
        : CanDoLevel.None;

    /// <summary>Câu đúng lẫn với câu của hai việc khác.</summary>
    public static (IReadOnlyList<string> Options, int Answer) Question(CanDoItem item, int seed)
    {
        var random = new Random(seed);
        var options = All.Where(i => i.Id != item.Id && i.Lesson / 6 != item.Lesson / 6).OrderBy(_ => random.Next()).Take(2).Select(i => i.Example).Append(item.Example).OrderBy(_ => random.Next()).ToList();
        return (options, options.IndexOf(item.Example));
    }
}

public sealed class CanDoService(ILearnerStore store, WordBank bank, IDateTimeProvider clock, IXpStreakCalculator days)
{
    public async Task<IReadOnlyList<CanDoRow>> ListAsync(CancellationToken ct = default)
    {
        var records = (await store.ListAsync<CanDoRecord>(LearnerKinds.CanDo, ct).ConfigureAwait(false)).ToDictionary(r => r.Key, r => r.Value);
        var rehearsed = (await store.ListAsync<PlannedEvent>(LearnerKinds.Event, ct).ConfigureAwait(false)).Where(e => e.Value.Rehearsed).Select(e => e.Value.Situation).ToHashSet();
        int reached = await bank.LessonsReachedAsync(ct).ConfigureAwait(false);
        return CanDoList.All.Select(i => new CanDoRow(i, CanDoList.LevelOf(i, records.GetValueOrDefault(i.Id), reached, rehearsed), records.GetValueOrDefault(i.Id)?.UseCount ?? 0)).ToList();
    }

    /// <summary>Số lần dùng thật: tự ghi trong sổ, cộng những câu đã chạm ở "Thế nào rồi?".</summary>
    public async Task<int> RealUsesAsync(CancellationToken ct = default) =>
        (await store.ListAsync<CanDoRecord>(LearnerKinds.CanDo, ct).ConfigureAwait(false)).Sum(r => r.Value.UseCount)
        + (await store.ListAsync<PlannedEvent>(LearnerKinds.Event, ct).ConfigureAwait(false)).Sum(e => e.Value.Used.Count);

    public async Task DidInAppAsync(string id, CancellationToken ct = default)
    {
        await SaveAsync(id, r => r with { InApp = true }, ct).ConfigureAwait(false);
        await store.CountAsync(LearnerFeatures.CanDo, finished: true, ct).ConfigureAwait(false);
    }

    public Task UsedAsync(string id, CancellationToken ct = default) =>
        SaveAsync(id, r => r with { Uses = [.. r.Uses ?? [], days.ResolveLocalDate(clock.UtcNow, "Asia/Ho_Chi_Minh").ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)] }, ct);

    /// <summary>Bấm nhầm thì gỡ lần ghi gần nhất.</summary>
    public Task UndoUseAsync(string id, CancellationToken ct = default) => SaveAsync(id, r => r with { Uses = r.Uses is { Count: > 0 } uses ? uses[..^1] : [] }, ct);

    private async Task SaveAsync(string id, Func<CanDoRecord, CanDoRecord> change, CancellationToken ct) =>
        await store.SaveAsync(LearnerKinds.CanDo, id, change(await store.GetAsync<CanDoRecord>(LearnerKinds.CanDo, id, ct).ConfigureAwait(false) ?? new CanDoRecord()), ct).ConfigureAwait(false);
}
