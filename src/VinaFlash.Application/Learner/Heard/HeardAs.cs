using VinaFlash.Application.Learner.Teach;

namespace VinaFlash.Application.Learner.Heard;

/// <param name="Same">Các cách viết khác của cùng một âm, máy viết ra cái nào cũng là đúng.</param>
public sealed record HeardWord(string Word, string Meaning, IReadOnlyList<string> Same)
{
    public bool Is(string token) => token == Word || Same.Contains(token);
}

/// <summary>Một nhóm từ chỉ khác nhau ở đúng chỗ người Việt hay lẫn.</summary>
public sealed record HeardSet(string Id, string Name, string Tip, IReadOnlyList<HeardWord> Words);

public enum HeardResult
{
    Right,
    /// <summary>Máy có nghĩ tới từ đúng nhưng chọn từ khác.</summary>
    Near,
    /// <summary>Máy nghe ra một từ khác.</summary>
    Other,
    /// <summary>Máy không nghe ra gì. Có thể do ồn, không phải lỗi người học.</summary>
    Unclear
}

/// <param name="Text">Đúng nguyên văn máy viết ra.</param>
/// <param name="Mistaken">Từ trong cùng nhóm mà máy nghe nhầm sang, nếu có.</param>
public sealed record HeardVerdict(HeardResult Result, string Text, HeardWord? Mistaken = null);

public sealed record HeardProgress(int ListenRight = 0, int ListenTotal = 0, List<string>? Heard = null)
{
    public IReadOnlyList<string> Words => Heard ?? [];
}

public static class HeardAs
{
    public static readonly IReadOnlyList<HeardSet> Sets = Read();

    /// <summary>Câu đệm giống nhau cho mọi từ, để máy không đoán được từ theo ngữ cảnh.</summary>
    public static string Carrier(string word) => $"The word is {word}.";

    /// <summary>
    /// Những câu máy được phép nghe ra khi luyện nhóm này: mọi từ trong nhóm, ngang nhau, có hoặc không có câu đệm.
    /// Không nói từ nào là từ đang hỏi.
    /// </summary>
    public static IReadOnlyList<string> Choices(HeardSet set) => [.. set.Words.SelectMany(w => new[] { $"the word is {w.Word}", w.Word })];

    /// <summary>Chữ hiện ra khi máy nghe thấy một từ không thuộc nhóm.</summary>
    private const string Unlisted = "(một từ khác)";

    public static HeardSet? Find(string? id) => Sets.FirstOrDefault(s => s.Id == id);

    /// <param name="heard">Các khả năng máy đưa ra, chắc nhất đứng trước.</param>
    public static HeardVerdict Judge(HeardSet set, HeardWord target, IReadOnlyList<string> heard)
    {
        string text = (heard.FirstOrDefault(h => !string.IsNullOrWhiteSpace(h))?.Trim() ?? "").Replace("[unk]", Unlisted);
        var said = Said(text);
        if (said.Count == 0) return new(HeardResult.Unclear, text);
        if (said.Any(target.Is)) return new(HeardResult.Right, text);
        var mistaken = set.Words.FirstOrDefault(w => said.Any(w.Is));
        return new(heard.Skip(1).Any(h => Said(h).Any(target.Is)) ? HeardResult.Near : HeardResult.Other, text, mistaken);
    }

    /// <summary>Bỏ câu đệm, chỉ giữ phần sau "is". Người học đọc trống mỗi từ cũng được.</summary>
    private static List<string> Said(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(WordForms.Normalize).Where(w => w.Length > 0).ToList();
        int start = words.FindIndex(w => w is "is" or "was") is var at and >= 0 ? at + 1 : words is ["the", "word", ..] ? 2 : 0;
        return words.Skip(start).ToList();
    }

    private static List<HeardSet> Read()
    {
        var all = new List<HeardSet>();
        List<HeardWord> words = [];
        foreach (string line in ContentFile.Text("heard-as.txt").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#'))
        {
            string[] cells = (line.StartsWith("==") ? line[2..] : line).Split('|').Select(c => c.Trim()).ToArray();
            if (cells.Length != 3) throw new FormatException("heard-as.txt: " + line);
            if (line.StartsWith("==")) all.Add(new HeardSet(cells[0], cells[1], cells[2], words = []));
            else words.Add(new HeardWord(cells[0], cells[1], cells[2].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)));
        }

        return all;
    }
}
