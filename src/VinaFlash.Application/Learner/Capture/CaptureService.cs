using System.Text.RegularExpressions;

namespace VinaFlash.Application.Learner.Capture;

/// <param name="Sentence">Câu chứa từ đó, rỗng nếu người học chỉ chọn đúng một từ.</param>
public sealed record CaptureHit(WordEntry Entry, string Sentence, bool Saved);

/// <param name="More">Còn từ khác trong đoạn nhưng không liệt kê hết.</param>
public sealed record CaptureResult(string Text, IReadOnlyList<CaptureHit> Hits, bool More = false);

/// <summary>Tách chữ người học vừa chọn ở app khác thành các từ tra được. Thuần logic.</summary>
public static partial class CaptureText
{
    public const int MaxLength = 1000, MaxSentence = 200, MaxPhraseWords = 3;

    public static string Clean(string? raw)
    {
        string text = Spaces().Replace(raw ?? "", " ").Trim();
        return text.Length <= MaxLength ? text : text[..MaxLength];
    }

    /// <summary>Từng từ kèm câu chứa nó, theo thứ tự xuất hiện, không lặp.</summary>
    public static IReadOnlyList<(string Word, string Sentence)> Words(string text)
    {
        var found = new List<(string, string)>();
        var seen = new HashSet<string>();
        foreach (string sentence in SentenceEnd().Split(Links().Replace(text, " ")).Select(s => s.Trim()).Where(s => s.Length > 0))
        {
            var words = WordForms.Split(sentence).ToList();
            foreach (string word in words)
            {
                // Tên miền, email, mã số không phải từ để học
                if (!Plain().IsMatch(word) || !seen.Add(word)) continue;
                found.Add((word, words.Count == 1 ? "" : Around(sentence, word)));
            }
        }

        return found;
    }

    /// <summary>Câu quá dài thì chỉ giữ khúc quanh từ đó.</summary>
    private static string Around(string sentence, string word)
    {
        if (sentence.Length <= MaxSentence) return sentence;
        int at = Math.Max(0, sentence.IndexOf(word, StringComparison.OrdinalIgnoreCase));
        int from = Math.Clamp(at - MaxSentence / 2, 0, sentence.Length - MaxSentence);
        if (from > 0) from = sentence.IndexOf(' ', from) is var gap and >= 0 && gap <= at ? gap + 1 : from;
        string cut = sentence[from..Math.Min(sentence.Length, from + MaxSentence)];
        if (from + cut.Length < sentence.Length && cut.LastIndexOf(' ') is var last && last > at - from + word.Length) cut = cut[..last];
        return cut.Trim();
    }

    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"(?<=[.!?])\s+")] private static partial Regex SentenceEnd();
    [GeneratedRegex(@"\S*(?:://|@|www\.)\S*")] private static partial Regex Links();
    [GeneratedRegex(@"^[a-z]+(?:'[a-z]+)?$")] private static partial Regex Plain();
}

/// <summary>Tra và lưu chữ bắt được. Mọi việc xảy ra trên máy; chữ không lưu thì không giữ lại ở đâu.</summary>
public sealed class CaptureService(IWordLookup lookup, WordBank bank, ILearnerStore store)
{
    public const int MaxHits = 12;

    public async Task<CaptureResult> LookAsync(string? raw, CancellationToken ct = default)
    {
        string text = CaptureText.Clean(raw);
        if (text.Length == 0) return new(text, []);
        var saved = (await bank.LoadAsync(ct).ConfigureAwait(false)).Words.Select(w => w.Front.ToLowerInvariant()).ToHashSet();
        var words = CaptureText.Words(text);
        // Chọn đúng một cụm ngắn thì thử tra cả cụm trước, ví dụ "ice cream"
        if (words.Count is > 1 and <= CaptureText.MaxPhraseWords && await lookup.FindAsync(text, ct).ConfigureAwait(false) is { } phrase && phrase.Word.Contains(' '))
            return new(text, [new(phrase, "", saved.Contains(phrase.Word))]);

        var hits = new List<CaptureHit>();
        bool more = false;
        foreach (var (word, sentence) in words)
        {
            // Từ ai cũng biết (I, the, is...) chỉ hiện khi được chọn riêng
            if (words.Count > 1 && WordForms.IsIn(WordSnapshot.Base, word)) continue;
            if (await lookup.FindAsync(word, ct).ConfigureAwait(false) is not { Senses.Count: > 0 } entry || hits.Any(h => h.Entry.Word == entry.Word)) continue;
            if (hits.Count == MaxHits)
            {
                more = true;
                break;
            }

            hits.Add(new(entry, sentence, saved.Contains(entry.Word.ToLowerInvariant())));
        }

        return new(text, hits, more);
    }

    /// <summary>Đưa vào bộ thẻ, từ đó Dạy Nghé và ôn tập đều gặp. Trả về false nếu đã có sẵn.</summary>
    public async Task<bool> SaveAsync(CaptureHit hit, CancellationToken ct = default)
    {
        bool added = await bank.AddAsync(hit.Entry.Word, hit.Entry.Short, hit.Entry.Phonetic, hit.Sentence, ct).ConfigureAwait(false);
        await store.CountAsync(LearnerFeatures.Capture, finished: true, ct).ConfigureAwait(false);
        return added;
    }

    public Task OpenedAsync(CancellationToken ct = default) => store.CountAsync(LearnerFeatures.Capture, ct: ct);
}
