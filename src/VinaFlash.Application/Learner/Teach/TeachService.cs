using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;

namespace VinaFlash.Application.Learner.Teach;

public sealed record DiaryLine(string Id, string En, string Vi);

/// <summary>Một trang nhật ký. Chữ được lưu nguyên để bản nội dung sau có sửa thì trang cũ vẫn như lúc người học đọc.</summary>
/// <param name="Alone">Nghé tự viết trong lúc người học vắng.</param>
public sealed record DiaryPage(List<DiaryLine> Lines, int WordsKnown, bool Alone = false);

public sealed record ExamResult(int Right, int Total);

/// <param name="Taught">Số lượt người học dạy đúng ngay.</param>
public sealed record TeachSummary(int Taught, int Total, DiaryPage Diary);

/// <summary>Nối bài dạy với trí nhớ thật: từ thì ghi vào lịch ôn, quy tắc thì ghi vào trí nhớ của Nghé.</summary>
public sealed class TeachService(WordBank bank, ILearnerStore store, IDateTimeProvider clock, IXpStreakCalculator days)
{
    private const int MaxPagesWhileAway = 3;

    public DateOnly Today => days.ResolveLocalDate(clock.UtcNow, "Asia/Ho_Chi_Minh");

    private static string KeyOf(DateOnly day) => day.ToString("yyyy-MM-dd");

    public async Task<IReadOnlyList<TeachTurn>> PlanAsync(CancellationToken ct = default)
    {
        var memory = (await store.ListAsync<RuleMemory>(LearnerKinds.Rule, ct).ConfigureAwait(false)).ToDictionary(e => e.Key, e => e.Value);
        return TeachPlanner.Plan(await bank.LoadAsync(ct).ConfigureAwait(false), memory, await bank.LessonsReachedAsync(ct).ConfigureAwait(false), clock.UtcNow, Seed(memory));
    }

    /// <summary>Dạy thêm lần nữa trong ngày thì được câu khác.</summary>
    private int Seed(Dictionary<string, RuleMemory> memory) => Today.DayNumber * 1000 + memory.Values.Sum(m => m.Right + m.Wrong);

    public Task AnswerWordAsync(LearnerWord word, bool right, CancellationToken ct = default) => bank.ReviewAsync(word.CardId, right, ct);

    public async Task AnswerSentenceAsync(TeachSentence sentence, bool right, CancellationToken ct = default)
    {
        var before = await store.GetAsync<RuleMemory>(LearnerKinds.Rule, sentence.RuleId, ct).ConfigureAwait(false) ?? new RuleMemory();
        await store.SaveAsync(LearnerKinds.Rule, sentence.RuleId, before.After(sentence.Id, right, clock.UtcNow), ct).ConfigureAwait(false);
    }

    public async Task<TeachSummary> FinishAsync(int right, int total, CancellationToken ct = default)
    {
        var page = await WriteAsync(Today, alone: false, ct).ConfigureAwait(false);
        await store.CountAsync(LearnerFeatures.Teach, finished: true, ct).ConfigureAwait(false);
        return new TeachSummary(right, total, page);
    }

    public Task<IReadOnlyList<LearnerEntry<DiaryPage>>> DiaryAsync(CancellationToken ct = default) => store.ListAsync<DiaryPage>(LearnerKinds.Diary, ct);

    /// <summary>Người học vắng vài hôm thì có vài trang Nghé tự viết. Chỉ kể chuyện vui, không nhắc chuyện vắng mặt.</summary>
    public async Task<IReadOnlyList<DiaryPage>> CatchUpAsync(CancellationToken ct = default)
    {
        var pages = await DiaryAsync(ct).ConfigureAwait(false);
        if (pages.Count == 0 || !DateOnly.TryParseExact(pages[^1].Key, "yyyy-MM-dd", out var last)) return [];
        int missed = Today.DayNumber - last.DayNumber - 1;
        var written = new List<DiaryPage>();
        for (int i = Math.Min(missed, MaxPagesWhileAway); i > 0; i--) written.Add(await WriteAsync(Today.AddDays(-i), alone: true, ct).ConfigureAwait(false));
        return written;
    }

    private async Task<DiaryPage> WriteAsync(DateOnly day, bool alone, CancellationToken ct)
    {
        var words = await bank.LoadAsync(ct).ConfigureAwait(false);
        var pages = await DiaryAsync(ct).ConfigureAwait(false);
        var today = pages.FirstOrDefault(p => p.Key == KeyOf(day))?.Value;
        var page = DiaryWriter.Write(words, pages.Where(p => p.Key != KeyOf(day)).Select(p => p.Value).ToList(), today, day, alone);
        await store.SaveAsync(LearnerKinds.Diary, KeyOf(day), page, ct).ConfigureAwait(false);
        return page;
    }

    // ----- Thi cuối tuần -----

    private DateOnly Week => Today.AddDays(-(((int)Today.DayOfWeek + 6) % 7));

    /// <summary>Mở từ thứ Bảy tới hết Chủ nhật, khi đã ôn đủ từ để hỏi và tuần này chưa thi.</summary>
    public async Task<IReadOnlyList<MeaningTurn>?> ExamAsync(CancellationToken ct = default)
    {
        if (Today.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) return null;
        if (await store.GetAsync<ExamResult>(LearnerKinds.Exam, KeyOf(Week), ct).ConfigureAwait(false) is not null) return null;
        var turns = TeachPlanner.Exam(await bank.LoadAsync(ct).ConfigureAwait(false), Week.DayNumber);
        return turns.Count == TeachPlanner.ExamWords ? turns : null;
    }

    public async Task<ExamResult> FinishExamAsync(int right, int total, CancellationToken ct = default)
    {
        var result = new ExamResult(right, total);
        await store.SaveAsync(LearnerKinds.Exam, KeyOf(Week), result, ct).ConfigureAwait(false);
        return result;
    }
}

/// <summary>Nghé viết nhật ký bằng những câu mà từ khóa đã được dạy. Biết càng nhiều thì trang càng dài.</summary>
public static class DiaryWriter
{
    public const int MaxLines = 8;

    public static int LinesFor(int remembered) => Math.Clamp(2 + remembered / 15, 2, MaxLines);

    public static DiaryPage Write(WordSnapshot words, IReadOnlyList<DiaryPage> earlier, DiaryPage? sameDay, DateOnly day, bool alone)
    {
        var random = new Random(day.DayNumber);
        var used = earlier.SelectMany(p => p.Lines).Select(l => l.Id).ToList();
        var open = TeachContent.Diary.Where(s => s.Needs.Length == 0 || words.HasMet(s.Needs)).ToList();
        var lines = sameDay?.Lines.ToList() ?? [];
        int target = LinesFor(words.RememberedCount);
        // Câu chưa kể trước (câu khởi đầu trước hết), hết thì kể lại câu lâu rồi chưa nhắc
        foreach (var seed in open.Where(s => lines.All(l => l.Id != s.Id)).OrderBy(s => used.LastIndexOf(s.Id)).ThenBy(s => s.Needs.Length == 0 ? 0 : 1)
                     .ThenBy(_ => random.Next()).Take(Math.Max(0, target - lines.Count)))
        {
            lines.Add(new DiaryLine(seed.Id, seed.English, seed.Vietnamese));
        }

        return new DiaryPage(lines, words.RememberedCount, alone && sameDay is null);
    }
}
