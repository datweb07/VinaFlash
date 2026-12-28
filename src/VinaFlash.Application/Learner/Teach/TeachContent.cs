namespace VinaFlash.Application.Learner.Teach;

public sealed record TeachRule(string Id, string Group, string Reason);

/// <summary>Một câu Nghé nói có một chỗ sai.</summary>
/// <param name="Before">Phần trước chỗ sai.</param>
/// <param name="Spot">Chỗ sai, có thể nhiều từ.</param>
/// <param name="Fix">Sửa thành; rỗng nghĩa là bỏ hẳn chỗ đó.</param>
/// <param name="Next">Câu sau Nghé nói đúng, áp dụng điều vừa được dạy.</param>
public sealed record TeachSentence(string Id, string RuleId, int Lesson, string Before, string Spot, string After, string Fix,
    IReadOnlyList<string> OtherFixes, string Meaning, string Next)
{
    public string Wrong => Join(Before, Spot, After);
    public string Right => Join(Before, Fix, After);

    private static string Join(params string[] parts)
    {
        string text = string.Join(' ', parts.Select(p => p.Trim()).Where(p => p.Length > 0));
        foreach (char mark in ".,!?") text = text.Replace(" " + mark, mark.ToString());
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }
}

public sealed record NaturalPair(string Id, int Lesson, string Situation, string Natural, string Odd, string Why);

public sealed record DiarySeed(string Id, string Needs, string English, string Vietnamese);

/// <summary>Đọc các tệp nghe-*.txt. Mỗi dòng một mục, các ô cách nhau bằng dấu gạch đứng.</summary>
public static class TeachContent
{
    public static readonly IReadOnlyList<TeachRule> Rules = Rows("nghe-rules.txt", 3).Select(p => new TeachRule(p[0], p[1], p[2])).ToList();
    public static readonly IReadOnlyList<TeachSentence> Sentences = Rows("nghe-sentences.txt", 7).Select(Sentence).ToList();
    public static readonly IReadOnlyList<NaturalPair> Pairs = Rows("nghe-natural.txt", 5).Select(p => new NaturalPair(IdOf(p[2]), Ordinal(p[0]), p[1], p[2], p[3], p[4])).ToList();
    public static readonly IReadOnlyList<DiarySeed> Diary = Rows("nghe-diary.txt", 3).Select(p => new DiarySeed(IdOf(p[1]), p[0], p[1], p[2])).ToList();

    public static TeachRule Rule(string id) => Rules.First(r => r.Id == id);

    /// <summary>Mã bài 403 là chương 4 bài 3, tức bài thứ 21 của khóa.</summary>
    public static int Ordinal(string lesson) => (int.Parse(lesson) / 100 - 1) * 6 + int.Parse(lesson) % 100;

    public static IEnumerable<string[]> Rows(string file, int cells) => ContentFile.Text(file).Split('\n').Where(l => l.Trim().Length > 0 && !l.StartsWith('#'))
        .Select(l => l.Split('|').Select(c => c.Trim()).ToArray())
        .Select(p => p.Length == cells ? p : throw new FormatException($"{file}: {string.Join(" | ", p)}"));

    /// <summary>Mã ngắn lấy từ chính nội dung: thêm bớt dòng khác không làm lệch dữ liệu đã lưu.</summary>
    public static string IdOf(string text)
    {
        uint hash = 2166136261;
        foreach (char c in text) hash = (hash ^ c) * 16777619;
        return hash.ToString("x8");
    }

    private static TeachSentence Sentence(string[] p)
    {
        int open = p[2].IndexOf('['), close = p[2].IndexOf(']');
        return new TeachSentence(IdOf(p[2]), p[0], Ordinal(p[1]), p[2][..open], p[2][(open + 1)..close], p[2][(close + 1)..], p[3] == "(bỏ đi)" ? "" : p[3],
            p[4].Split(';').Select(o => o.Trim()).ToList(), p[5], p[6]);
    }
}
