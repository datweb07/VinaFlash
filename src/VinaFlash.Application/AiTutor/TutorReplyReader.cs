using System.Globalization;
using System.Text;

namespace VinaFlash.Application.AiTutor;

public enum TutorPart { Face, Say, Meaning, Fix, Hint, Word, Keep, Forget }

public readonly record struct TutorPiece(TutorPart Part, string Text);

/// <summary>
/// Đọc câu trả lời của AI trong lúc nó còn đang tới, đứt ở chữ nào cũng được. Lời nói được nhả ra từng câu,
/// các phần khác nhả ra khi hết dòng.
/// </summary>
public sealed class TutorReplyReader
{
    private static readonly (string Tag, TutorPart Part)[] Tags =
    [
        ("FACE", TutorPart.Face), ("REPLY", TutorPart.Say), ("VI", TutorPart.Meaning), ("FIX", TutorPart.Fix),
        ("HINT", TutorPart.Hint), ("WORD", TutorPart.Word), ("KEEP", TutorPart.Keep), ("FORGET", TutorPart.Forget)
    ];
    private const int LongestTag = 6;

    private readonly StringBuilder _line = new();
    private TutorPart? _part;
    private TutorPart? _last;

    /// <summary>AI quên nhãn: mở đầu bằng tên nét mặt trần trụi. Các dòng sau phải tự đoán theo nội dung.</summary>
    private bool _bare;

    public IReadOnlyList<TutorPiece> Feed(string? text)
    {
        List<TutorPiece> found = [];
        foreach (char c in text ?? string.Empty)
        {
            if (c is '\n' or '\r')
            {
                CloseLine(found);
                continue;
            }

            if (_part == TutorPart.Say && char.IsWhiteSpace(c) && EndsSentence(_line.ToString()))
            {
                Say(found);
                continue;
            }

            _line.Append(c);
            _part ??= Decide();
        }
        return found;
    }

    /// <summary>Hết câu trả lời: nhả nốt dòng cuối dù nó không có dấu xuống dòng.</summary>
    public IReadOnlyList<TutorPiece> End()
    {
        List<TutorPiece> found = [];
        CloseLine(found);
        return found;
    }

    /// <summary>Đủ chữ để biết dòng này là phần nào chưa. Biết rồi thì bỏ nhãn khỏi dòng.</summary>
    private TutorPart? Decide()
    {
        string line = _line.ToString().TrimStart(' ', '*', '-', '#');
        int colon = line.IndexOf(':');
        if (colon < 0) return line.Length > LongestTag + 3 && !Waits(line) ? Untagged() : null;
        string name = line[..colon].Trim(' ', '*');
        foreach (var (tag, part) in Tags)
        {
            if (!name.Equals(tag, StringComparison.OrdinalIgnoreCase)) continue;
            _line.Clear().Append(line[(colon + 1)..].TrimStart(' ', '*'));
            return part;
        }
        return Waits(line) ? null : Untagged();
    }

    /// <summary>Dòng không nhãn đầu tiên mở đầu bằng tên nét mặt, hay đứng sau lời nói, thì đọc hết dòng mới biết nó là gì.</summary>
    private bool Waits(string line) => _last is null ? BareFace(line) is not null : _last == TutorPart.Say || _bare && _last != TutorPart.Face;

    /// <summary>"TIRED" hay "SAD That sounds hard": AI viết nét mặt mà bỏ chữ FACE. Phải viết hoa hết, để "Happy birthday!" vẫn là lời nói.</summary>
    private static string? BareFace(string line)
    {
        string word = line.Split(' ', 2)[0];
        return word.Length > 2 && !word.Any(char.IsLower) && BongFaces.Feelings.Any(f => f.Code().Equals(word, StringComparison.OrdinalIgnoreCase)) ? word : null;
    }

    private TutorPart Guess(string line) =>
        line.Contains("=>", StringComparison.Ordinal) ? TutorPart.Fix
        : MixedText.HasVietnamese(line) && !line.Contains('=') ? TutorPart.Meaning
        : _bare && line.Contains('=') ? TutorPart.Word
        : _bare && _last is not (null or TutorPart.Face) ? TutorPart.Hint
        : Untagged();

    /// <summary>Lời cũ của AI, viết lại đúng khuôn nó phải trả lời. Đưa lời trần thì mô hình nhỏ bắt chước và bỏ luôn nhãn.</summary>
    public static string Written(string said, AiTutorNotes? notes)
    {
        var sb = new StringBuilder();
        if (notes?.Face is { Length: > 0 } face) sb.Append("FACE: ").Append(face).Append('\n');
        sb.Append("REPLY: ").Append(said);
        if (notes?.MeaningVi is { Length: > 0 } meaning) sb.Append("\nVI: ").Append(meaning);
        foreach (string hint in notes?.Hints ?? []) sb.Append("\nHINT: ").Append(hint);
        return sb.ToString();
    }

    /// <summary>Dòng không nhãn là lời nói tiếp theo. Sau phần nghĩa hay góp ý thì không, kẻo đọc cả ghi chú lên loa.</summary>
    private TutorPart Untagged() => _last is null or TutorPart.Face or TutorPart.Say ? TutorPart.Say : _last.Value;

    private void CloseLine(List<TutorPiece> found)
    {
        if (_line.ToString().Trim().Length > 0)
        {
            if (_part is null && _last is null && BareFace(_line.ToString().Trim()) is { } face)
            {
                found.Add(new TutorPiece(TutorPart.Face, face.ToLowerInvariant()));
                (_bare, _last) = (true, TutorPart.Face);
                string rest = _line.ToString().Trim()[face.Length..];
                _line.Clear().Append(rest);
                if (rest.Trim().Length == 0) return;
            }

            _part ??= Decide() ?? Guess(_line.ToString());
            if (_part == TutorPart.Say) Say(found);
            else if (_line.ToString().Trim() is { Length: > 0 } text) found.Add(new TutorPiece(_part.Value, text));
        }
        if (_part is not null) _last = _part;
        _part = null;
        _line.Clear();
    }

    private void Say(List<TutorPiece> found)
    {
        foreach (string sentence in Sentences(_line.ToString())) found.Add(new TutorPiece(TutorPart.Say, sentence));
        _line.Clear();
    }

    /// <summary>Tách lời nói thành từng câu, bỏ biểu tượng và ký hiệu mà bộ đọc sẽ đọc thành tiếng.</summary>
    public static IReadOnlyList<string> Sentences(string? text)
    {
        List<string> all = [];
        var now = new StringBuilder();
        foreach (char c in Clean(text))
        {
            if (c == ' ' && EndsSentence(now.ToString()))
            {
                all.Add(now.ToString().Trim());
                now.Clear();
            }
            else now.Append(c);
        }
        if (now.ToString().Trim() is { Length: > 0 } rest) all.Add(rest);
        return [.. all.Where(s => s.Any(char.IsLetterOrDigit))];
    }

    private static string Clean(string? text)
    {
        var kept = new StringBuilder();
        foreach (Rune r in (text ?? string.Empty).EnumerateRunes())
        {
            if (r.Value is '*' or '#' or '`' or '_' or 0xFE0F or 0x200D) continue;
            if (Rune.GetUnicodeCategory(r) is UnicodeCategory.OtherSymbol or UnicodeCategory.Surrogate or UnicodeCategory.PrivateUse) continue;
            if (Rune.IsWhiteSpace(r))
            {
                if (kept.Length > 0 && kept[^1] != ' ') kept.Append(' ');
            }
            else kept.Append(r.ToString());
        }
        return kept.ToString().Trim();
    }

    private static readonly HashSet<string> Short = new(StringComparer.OrdinalIgnoreCase) { "mr", "mrs", "ms", "dr", "st", "vs", "e.g", "i.e", "a.m", "p.m", "no", "prof", "jr", "sr" };

    private static bool EndsSentence(string text)
    {
        string s = text.TrimEnd(' ', '"', '\'', '”', '’', ')', ']');
        if (s.Length == 0) return false;
        if (s[^1] is '!' or '?' or '…') return true;
        if (s[^1] != '.') return false;
        string word = s[(s.LastIndexOf(' ') + 1)..].TrimEnd('.').TrimStart('"', '\'', '(', '“');
        // "No." đứng một mình là một câu, "No. 5" thì hiếm gặp trong lời trò chuyện
        if (word.Equals("no", StringComparison.OrdinalIgnoreCase)) return true;
        return !(Short.Contains(word) || word.Length == 1 && char.IsLetter(word[0]) && word is not ("I" or "a") || word.Length > 0 && word.All(char.IsDigit) && s.Trim() == word + ".");
    }
}

/// <summary>Gom các mẩu đã đọc thành lời nói và những gì đi kèm, bỏ phần không qua được bộ lọc.</summary>
public sealed class TutorReplyCollector
{
    public const int MaxHints = 3, MaxWords = 3, MaxKeep = 2;

    private readonly List<string> _hints = [];
    private readonly List<AiTutorWordDto> _words = [];
    private AiTutorNotes _notes = new();

    public List<string> Said { get; } = [];
    public List<string> Keep { get; } = [];
    public List<int> Forget { get; } = [];
    public BongFace? Face { get; private set; }
    public AiTutorNotes Notes => _notes with { Hints = _hints, Words = _words, Face = Face?.Code() };

    /// <summary>Nhận một mẩu. Trả về true khi nó dùng được.</summary>
    public bool Add(TutorPiece piece)
    {
        string text = piece.Text;
        switch (piece.Part)
        {
            case TutorPart.Face when Face is null:
                Face = BongFaces.Read(text);
                return true;
            case TutorPart.Say:
                Said.Add(text);
                return true;
            case TutorPart.Meaning when Allowed(text, 600) && !MixedText.LostItsMarks(text):
                _notes = _notes with { MeaningVi = _notes.MeaningVi is { } before ? $"{before} {text}" : text };
                return true;
            case TutorPart.Hint when _hints.Count < MaxHints && Allowed(text, 120):
                _hints.Add(text);
                return true;
            case TutorPart.Word when _words.Count < MaxWords && Allowed(text, 120):
                int equals = text.IndexOf('=');
                // Mô hình đôi khi viết nhầm cả câu góp ý vào dòng từ mới
                if (equals <= 0 || equals >= text.Length - 1 || text[equals + 1] == '>' || text[..equals].Contains(':') || text[..equals].Trim().Split(' ').Length > 5) return false;
                _words.Add(new AiTutorWordDto(text[..equals].Trim(), text[(equals + 1)..].Trim()));
                return true;
            case TutorPart.Fix when Allowed(text, 600):
                string[] parts = text.Split('|', StringSplitOptions.TrimEntries);
                int arrow = parts[0].IndexOf("=>", StringComparison.Ordinal);
                if (arrow <= 0 || parts[0][(arrow + 2)..].Trim() is not { Length: > 0 } better) return false;
                string wrong = parts[0][..arrow].Trim();
                // AI đôi khi "sửa" một câu vốn đã đúng
                if (Same(wrong, better)) return false;
                _notes = _notes with { OriginalPhrase = wrong, SuggestedPhrase = better, ExplanationVi = parts.ElementAtOrDefault(1) ?? string.Empty, GrammarTipVi = parts.ElementAtOrDefault(2) ?? string.Empty };
                return true;
            case TutorPart.Keep when Keep.Count < MaxKeep:
                Keep.Add(text);
                return true;
            case TutorPart.Forget:
                Forget.AddRange(text.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries).Select(n => int.TryParse(n, out int i) ? i : 0).Where(i => i > 0));
                return true;
            default:
                return false;
        }
    }

    private static bool Same(string a, string b)
    {
        static string Bare(string s) => new([.. s.ToLowerInvariant().Where(char.IsLetterOrDigit)]);
        return Bare(a) == Bare(b);
    }

    private static bool Allowed(string text, int max) =>
        text.Length > 0 && text.Length <= max && AiTutorPolicyAndGuardEngine.ModerateOutput(text).Outcome == Domain.Enums.AiModerationOutcome.Allowed;
}
