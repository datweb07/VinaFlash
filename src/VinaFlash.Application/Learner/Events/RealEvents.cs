using System.Globalization;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner.Teach;
using VinaFlash.Application.Services;

namespace VinaFlash.Application.Learner.Events;

/// <param name="When">Lúc nào thì nói câu này.</param>
public sealed record EventLine(string Id, string When, string English, string Vietnamese);

/// <summary>Người ta nói một câu mình không chuẩn bị trước.</summary>
public sealed record Surprise(string English, string Vietnamese, string Reply, IReadOnlyList<string> OtherReplies);

public sealed record Situation(string Id, string Title, string Note, IReadOnlyList<EventLine> Lines, IReadOnlyList<Surprise> Surprises);

public static class Situations
{
    private const string RescueId = "cuu-nguy";
    private static readonly IReadOnlyList<Situation> Everything = Read();

    public static readonly IReadOnlyList<Situation> All = Everything.Where(s => s.Id != RescueId).ToList();

    /// <summary>Câu cứu nguy dùng cho mọi việc.</summary>
    public static readonly IReadOnlyList<EventLine> Rescue = Everything.Single(s => s.Id == RescueId).Lines;

    public static Situation? Find(string? id) => All.FirstOrDefault(s => s.Id == id);

    private static List<Situation> Read()
    {
        var all = new List<Situation>();
        List<EventLine> lines = [];
        List<Surprise> surprises = [];
        foreach (string line in ContentFile.Text("events.txt").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#'))
        {
            string[] cells = line[(line.StartsWith("==") ? 2 : 1)..].Split('|').Select(c => c.Trim()).ToArray();
            if (line.StartsWith("==")) all.Add(new Situation(cells[0], cells[1], cells[2], lines = [], surprises = []));
            else if (line[0] == '-') lines.Add(new EventLine(TeachContent.IdOf(cells[1]), cells[0], cells[1], cells[2]));
            else if (line[0] == '?') surprises.Add(new Surprise(cells[0], cells[1], cells[2], cells[3].Split(';').Select(c => c.Trim()).ToList()));
            else throw new FormatException("events.txt: " + line);
        }

        return all;
    }
}

public sealed record OwnLine(string English, string Vietnamese);

/// <summary>Một việc thật người học đã hẹn ngày. Lưu và đồng bộ theo tài khoản.</summary>
public sealed record PlannedEvent
{
    public string Situation { get; init; } = "";
    /// <summary>Ngày diễn ra, dạng yyyy-MM-dd theo giờ Việt Nam.</summary>
    public string Date { get; init; } = "";
    public List<string> Learned { get; init; } = [];
    public string? LastLearnedOn { get; init; }
    public bool Rehearsed { get; init; }
    /// <summary>Đã hỏi "Thế nào rồi?" xong, kể cả khi người học bỏ qua.</summary>
    public bool Closed { get; init; }
    public List<string> Used { get; init; } = [];
    public List<OwnLine> Own { get; init; } = [];

    public DateOnly Day => DateOnly.ParseExact(Date, Format, CultureInfo.InvariantCulture);

    public const string Format = "yyyy-MM-dd";
}

/// <summary>Learn: còn câu cần học. DoneToday: hôm nay đủ rồi. Rehearse: tổng dượt. Ready: xong hết, chờ ngày. Ask: đã qua ngày, hỏi thế nào rồi.</summary>
public enum EventStep { Learn, DoneToday, Rehearse, Ready, Ask, Closed }

public static class EventPlanner
{
    public const int LeastPerDay = 2;
    public const int RecallsInRehearsal = 5;

    public static int DaysLeft(PlannedEvent e, DateOnly today) => e.Day.DayNumber - today.DayNumber;

    public static EventStep StepOf(PlannedEvent e, Situation s, DateOnly today)
    {
        if (e.Closed) return EventStep.Closed;
        if (DaysLeft(e, today) < 0) return EventStep.Ask;
        if (s.Lines.Any(l => !e.Learned.Contains(l.Id)))
        {
            // Hôm trước và hôm đó thì học nốt cho kịp, không chia thêm nữa
            return DaysLeft(e, today) > 1 && e.LastLearnedOn == today.ToString(PlannedEvent.Format, CultureInfo.InvariantCulture) ? EventStep.DoneToday : EventStep.Learn;
        }

        return e.Rehearsed ? EventStep.Ready : EventStep.Rehearse;
    }

    /// <summary>Câu của hôm nay: phần còn lại chia đều cho số ngày, chừa ngày cuối để tổng dượt. Còn một ngày thì học hết.</summary>
    public static IReadOnlyList<EventLine> Today(PlannedEvent e, Situation s, DateOnly today)
    {
        var left = s.Lines.Where(l => !e.Learned.Contains(l.Id)).ToList();
        int days = Math.Max(1, DaysLeft(e, today) - 1);
        return left.Take(Math.Max(LeastPerDay, (left.Count + days - 1) / days)).ToList();
    }

    /// <summary>Tổng dượt: nhớ lại câu theo tình huống, xen những câu bất ngờ.</summary>
    public static IReadOnlyList<EventQuestion> Rehearsal(Situation s, int seed)
    {
        var random = new Random(seed);
        // Ba câu cần nhất luôn có mặt
        var lines = s.Lines.Take(3).Concat(s.Lines.Skip(3).OrderBy(_ => random.Next()).Take(RecallsInRehearsal - 3)).ToList();
        var questions = new List<EventQuestion>();
        for (int i = 0; i < lines.Count; i++)
        {
            questions.Add(Recall(lines[i], s, random));
            if (i > 0 && (i - 1) < s.Surprises.Count) questions.Add(Answering(s.Surprises[i - 1], random));
        }

        return questions;
    }

    public static EventQuestion Recall(EventLine line, Situation s, Random random)
    {
        var options = s.Lines.Where(l => l.Id != line.Id).OrderBy(_ => random.Next()).Take(2).Select(l => l.English).Append(line.English).OrderBy(_ => random.Next()).ToList();
        return new EventQuestion(null, line.When, options, options.IndexOf(line.English), line.Vietnamese);
    }

    private static EventQuestion Answering(Surprise surprise, Random random)
    {
        var options = surprise.OtherReplies.Append(surprise.Reply).OrderBy(_ => random.Next()).ToList();
        return new EventQuestion(surprise.English, surprise.Vietnamese, options, options.IndexOf(surprise.Reply), string.Empty);
    }
}

/// <param name="Heard">Câu người kia vừa nói; null nghĩa là tự nhớ câu của mình theo tình huống.</param>
/// <param name="Prompt">Tình huống, hoặc nghĩa của câu vừa nghe.</param>
public sealed record EventQuestion(string? Heard, string Prompt, IReadOnlyList<string> Options, int Answer, string Explain);

public sealed class EventService(ILearnerStore store, IDateTimeProvider clock, IXpStreakCalculator days)
{
    /// <summary>Phao hiện ở màn đầu từ ba ngày trước, và còn hỏi thăm trong bảy ngày sau.</summary>
    public const int ShowBefore = 3, AskWithin = 7;

    public DateOnly Today => days.ResolveLocalDate(clock.UtcNow, "Asia/Ho_Chi_Minh");

    public async Task<IReadOnlyList<LearnerEntry<PlannedEvent>>> ListAsync(CancellationToken ct = default) =>
        (await store.ListAsync<PlannedEvent>(LearnerKinds.Event, ct).ConfigureAwait(false)).Where(e => Situations.Find(e.Value.Situation) is not null && IsDate(e.Value.Date))
        .OrderBy(e => e.Value.Closed).ThenBy(e => e.Value.Date, StringComparer.Ordinal).ToList();

    private static bool IsDate(string text) => DateOnly.TryParseExact(text, PlannedEvent.Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    /// <summary>Việc gần nhất đáng hiện ở màn đầu; null nếu không có gì sắp tới.</summary>
    public async Task<LearnerEntry<PlannedEvent>?> NearestAsync(CancellationToken ct = default) =>
        (await ListAsync(ct).ConfigureAwait(false)).FirstOrDefault(e => !e.Value.Closed && EventPlanner.DaysLeft(e.Value, Today) is >= -AskWithin and <= ShowBefore);

    public Task<PlannedEvent?> FindAsync(string id, CancellationToken ct = default) => store.GetAsync<PlannedEvent>(LearnerKinds.Event, id, ct);

    public async Task<string> AddAsync(Situation situation, DateOnly day, CancellationToken ct = default)
    {
        string id = Guid.NewGuid().ToString("N")[..12];
        await SaveAsync(id, new PlannedEvent { Situation = situation.Id, Date = day.ToString(PlannedEvent.Format, CultureInfo.InvariantCulture) }, ct).ConfigureAwait(false);
        return id;
    }

    public Task SaveAsync(string id, PlannedEvent value, CancellationToken ct = default) => store.SaveAsync(LearnerKinds.Event, id, value, ct);

    public Task RemoveAsync(string id, CancellationToken ct = default) => store.RemoveAsync(LearnerKinds.Event, id, ct);

    public async Task<PlannedEvent> LearnedAsync(string id, PlannedEvent value, IEnumerable<EventLine> lines, CancellationToken ct = default)
    {
        value = value with { Learned = [.. value.Learned.Union(lines.Select(l => l.Id))], LastLearnedOn = Today.ToString(PlannedEvent.Format, CultureInfo.InvariantCulture) };
        await SaveAsync(id, value, ct).ConfigureAwait(false);
        return value;
    }
}
