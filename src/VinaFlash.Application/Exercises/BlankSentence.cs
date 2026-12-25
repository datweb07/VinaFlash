using System.Text.RegularExpressions;

namespace VinaFlash.Application.Exercises;

/// <summary>Câu có một hay nhiều chỗ trống "___", tách sẵn thành cụm để chỗ trống nằm ngay trong dòng chữ.</summary>
public sealed partial class BlankSentence
{
    /// <summary>Một mẩu chữ, hoặc một chỗ trống khi <see cref="Blank"/> từ 0 trở lên.</summary>
    public readonly record struct Piece(string Text, int Blank = -1);

    [GeneratedRegex("_{2,}")]
    private static partial Regex BlankRegex();

    // Dấu chấm của từ viết tắt không kết thúc câu
    [GeneratedRegex(@"\b(mr|mrs|ms|dr|st|no|vs|etc)\.$", RegexOptions.IgnoreCase)]
    private static partial Regex AbbreviationRegex();

    private readonly bool[] _starts;

    private BlankSentence(IReadOnlyList<IReadOnlyList<Piece>> chunks, bool[] starts)
    {
        Chunks = chunks;
        _starts = starts;
    }

    /// <summary>Mỗi cụm không được ngắt dòng ở giữa: "___." thì dấu chấm đi theo chỗ trống.</summary>
    public IReadOnlyList<IReadOnlyList<Piece>> Chunks { get; }

    public int BlankCount => _starts.Length;

    public static BlankSentence Parse(string? sentence)
    {
        string text = sentence ?? string.Empty;
        var starts = BlankRegex().Matches(text).Select(m => IsSentenceStart(text[..m.Index])).ToArray();
        var chunks = new List<IReadOnlyList<Piece>>();
        int blank = 0;
        foreach (string word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = new List<Piece>();
            int at = 0;
            foreach (Match m in BlankRegex().Matches(word))
            {
                if (m.Index > at) pieces.Add(new Piece(word[at..m.Index]));
                pieces.Add(new Piece(string.Empty, blank++));
                at = m.Index + m.Length;
            }

            if (at < word.Length) pieces.Add(new Piece(word[at..]));
            chunks.Add(pieces);
        }

        return new BlankSentence(chunks, starts);
    }

    private static bool IsSentenceStart(string before)
    {
        string text = before.TrimEnd(' ', '\t', '"', '\'', '“', '‘', '(', '-', '–', '—');
        return text.Length == 0 || text[^1] is '\n' or '!' or '?' or '…' || (text[^1] == '.' && !AbbreviationRegex().IsMatch(text));
    }

    public bool StartsSentence(int blank) => _starts[blank];

    /// <summary>Từ hiện ra ở một chỗ trống: đầu câu thì viết hoa, còn lại giữ như người soạn viết.</summary>
    public string Show(int blank, string word) => _starts[blank] ? Capitalize(word) : word;

    /// <summary>Mọi lựa chọn viết hoa như nhau khi chỗ trống ở đầu câu, để chữ hoa không làm lộ đáp án.</summary>
    public IReadOnlyList<string> Show(IReadOnlyList<string>? choices) =>
        (choices ?? []).Select(c => _starts.Length > 0 && _starts.All(s => s) ? Capitalize(c) : c).ToList();

    public string Fill(IReadOnlyList<string> words) => string.Join(' ', Chunks.Select(chunk =>
        string.Concat(chunk.Select(p => p.Blank < 0 ? p.Text : p.Blank < words.Count ? Show(p.Blank, words[p.Blank]) : "___"))));

    /// <summary>Nhiều chỗ trống thì đáp án viết theo thứ tự, cách nhau bằng dấu phẩy: "am, is".</summary>
    public static string Join(IEnumerable<string> words) => string.Join(", ", words);

    public static string[] Split(string answer) => answer.Split(',', StringSplitOptions.TrimEntries);

    private static string Capitalize(string word) => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];
}
