namespace VinaFlash.Application.Learner.Teach;

/// <summary>Nghé nhớ một quy tắc tới đâu. Dạy đúng ngay thì lâu mới hỏi lại, còn lúng túng thì mai hỏi lại.</summary>
public sealed record RuleMemory
{
    private static readonly int[] Days = [1, 3, 7, 14, 30, 60];

    public int Right { get; init; }
    public int Wrong { get; init; }
    public int Step { get; init; }
    public DateTime? DueAt { get; init; }
    /// <summary>Những câu đã gặp, mới nhất ở cuối.</summary>
    public List<string> Seen { get; init; } = [];

    public RuleMemory After(string sentenceId, bool right, DateTime now)
    {
        int step = right ? Math.Min(Step + 1, Days.Length) : 0;
        return this with
        {
            Right = Right + (right ? 1 : 0), Wrong = Wrong + (right ? 0 : 1), Step = step, DueAt = now.AddDays(Days[Math.Max(0, step - 1)]),
            Seen = [.. Seen.Where(s => s != sentenceId).TakeLast(11), sentenceId]
        };
    }
}

public abstract record TeachTurn;

/// <summary>Nghé quên một từ và hỏi nghĩa.</summary>
public sealed record MeaningTurn(LearnerWord Word, IReadOnlyList<string> Options, int Answer) : TeachTurn;

/// <summary>Nghé viết một câu. Có thể sai, có thể đã đúng, nên không đoán bừa được.</summary>
/// <param name="Spot">Vị trí các từ sai trong <paramref name="Words"/>; rỗng khi câu đã đúng.</param>
public sealed record SentenceTurn(TeachSentence Source, IReadOnlyList<string> Words, IReadOnlySet<int> Spot, IReadOnlyList<string> Fixes, int FixAnswer,
    IReadOnlyList<TeachRule> Reasons, int ReasonAnswer) : TeachTurn
{
    public bool IsFine => Spot.Count == 0;
    public string Text => string.Join(' ', Words);
}

/// <summary>Nghé phân vân giữa hai cách nói.</summary>
public sealed record NaturalTurn(NaturalPair Pair, IReadOnlyList<string> Options, int Answer) : TeachTurn;

/// <summary>Chọn lượt dạy cho hôm nay từ những gì người học đã học. Cùng đầu vào thì ra cùng bài.</summary>
public static class TeachPlanner
{
    public const int Turns = 6;
    public const int ExamWords = 8;
    /// <summary>Chưa học bài nào vẫn dạy được Nghé: dùng câu của ba bài đầu.</summary>
    public const int FirstLessons = 3;

    public static IReadOnlyList<TeachTurn> Plan(WordSnapshot words, IReadOnlyDictionary<string, RuleMemory> memory, int lessonsReached, DateTime now, int seed)
    {
        var random = new Random(seed);
        int reached = Math.Max(FirstLessons, lessonsReached);
        var turns = new List<TeachTurn>();

        var forgotten = words.Words.Where(w => w.State == WordState.Fading).OrderBy(w => w.DueAt).Take(3).ToList();
        if (forgotten.Count < 2) forgotten.AddRange(// Từ vừa bắt được hoặc vừa học đứng trước
            words.Words.Where(w => w.State == WordState.Learning).OrderByDescending(w => w.Since).Take(2 - forgotten.Count));
        var meanings = forgotten.Select(w => Meaning(w, words, random)).OfType<TeachTurn>().ToList();

        var pairs = TeachContent.Pairs.Where(p => p.Lesson <= reached).ToList();
        bool natural = pairs.Count > 0 && random.Next(2) == 0;
        int sentences = Turns - meanings.Count - (natural ? 1 : 0);
        // Mỗi buổi có ít nhất một câu Nghé viết đúng
        int fine = sentences >= 4 ? 1 + random.Next(2) : 1;
        var picked = Pick(memory, reached, sentences, now, random);
        var written = picked.Select((s, i) => Write(s, i < picked.Count - fine, random)).OrderBy(_ => random.Next()).ToList();
        // Câu đầu tiên là câu sai để người mới hiểu ngay trò chơi
        int firstWrong = written.FindIndex(t => !((SentenceTurn)t).IsFine);
        if (firstWrong > 0) (written[0], written[firstWrong]) = (written[firstWrong], written[0]);

        // Xen kẽ hỏi từ và sửa câu
        for (int i = 0; i < Math.Max(meanings.Count, written.Count); i++)
        {
            if (i < written.Count) turns.Add(written[i]);
            if (i < meanings.Count) turns.Add(meanings[i]);
        }

        if (natural) turns.Insert(Math.Min(3, turns.Count), Natural(pairs[random.Next(pairs.Count)], random));
        return turns;
    }

    /// <summary>Bài thi cuối tuần chỉ hỏi từ người học đã học: Nghé nhớ đúng những gì người học nhớ.</summary>
    public static IReadOnlyList<MeaningTurn> Exam(WordSnapshot words, int seed, int count = ExamWords)
    {
        var random = new Random(seed);
        return words.Words.Where(w => w.State != WordState.Learning).OrderBy(_ => random.Next()).Select(w => Meaning(w, words, random)).OfType<MeaningTurn>().Take(count).ToList();
    }

    private static List<TeachSentence> Pick(IReadOnlyDictionary<string, RuleMemory> memory, int reached, int count, DateTime now, Random random)
    {
        var open = TeachContent.Sentences.Where(s => s.Lesson <= reached).ToList();
        var chosen = new List<TeachSentence>();
        // Quy tắc đến hạn trước, rồi quy tắc chưa dạy, rồi quy tắc còn yếu
        var rules = open.GroupBy(s => s.RuleId).OrderBy(g => memory.GetValueOrDefault(g.Key) switch
        {
            { DueAt: { } due } when due <= now => 0,
            null => 1,
            _ => 2
        }).ThenBy(g => memory.GetValueOrDefault(g.Key)?.Step ?? 0).ThenBy(_ => random.Next()).ToList();
        for (int round = 0; chosen.Count < count && round < 3; round++)
        {
            foreach (var rule in rules)
            {
                if (chosen.Count >= count) break;
                var seen = memory.GetValueOrDefault(rule.Key)?.Seen ?? [];
                // Câu chưa gặp trước, gần bài đang học trước; hết câu mới thì lấy câu gặp lâu nhất
                var next = rule.Where(s => !chosen.Contains(s)).OrderBy(s => seen.IndexOf(s.Id)).ThenByDescending(s => s.Lesson).FirstOrDefault();
                if (next is not null) chosen.Add(next);
            }
        }

        return chosen;
    }

    public static SentenceTurn Write(TeachSentence sentence, bool wrong, Random random)
    {
        string text = wrong ? sentence.Wrong : sentence.Right;
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        var spot = new HashSet<int>();
        if (wrong)
        {
            int start = sentence.Before.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
            for (int i = 0; i < sentence.Spot.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length; i++) spot.Add(start + i);
        }

        var fixes = sentence.OtherFixes.Append(sentence.Fix).OrderBy(_ => random.Next()).ToList();
        var rule = TeachContent.Rule(sentence.RuleId);
        var reasons = TeachContent.Rules.Where(r => r.Group != rule.Group).OrderBy(_ => random.Next()).Take(2).Append(rule).OrderBy(_ => random.Next()).ToList();
        return new SentenceTurn(sentence, words, spot, fixes, fixes.IndexOf(sentence.Fix), reasons, reasons.IndexOf(rule));
    }

    private static NaturalTurn Natural(NaturalPair pair, Random random) =>
        random.Next(2) == 0 ? new(pair, [pair.Natural, pair.Odd], 0) : new(pair, [pair.Odd, pair.Natural], 1);

    /// <summary>Ba lựa chọn sai lấy từ thẻ khác; chưa đủ thẻ thì lấy nghĩa của từ trong nhật ký Nghé.</summary>
    private static MeaningTurn? Meaning(LearnerWord word, WordSnapshot all, Random random)
    {
        if (word.Back.Length == 0) return null;
        var others = all.Words.Select(w => w.Back).Concat(Spare).Where(b => b.Length > 0 && !Same(b, word.Back)).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(b => Spare.Contains(b)).ThenBy(_ => random.Next()).Take(3).ToList();
        var options = others.Append(word.Back).OrderBy(_ => random.Next()).ToList();
        return new MeaningTurn(word, options, options.IndexOf(word.Back));
    }

    private static readonly string[] Spare = ["cái ô", "con mèo", "ngọn núi", "chiếc thuyền", "đám mây"];

    /// <summary>"anh trai, em trai" và "em trai" không được cùng là lựa chọn.</summary>
    private static bool Same(string a, string b) =>
        a.Split(',').Select(p => p.Trim().ToLowerInvariant()).Intersect(b.Split(',').Select(p => p.Trim().ToLowerInvariant())).Any();
}
