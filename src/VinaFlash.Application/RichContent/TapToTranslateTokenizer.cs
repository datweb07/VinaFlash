using System.Text.RegularExpressions;

namespace VinaFlash.Application.RichContent;

/// <summary>
/// Bộ tách từ chạm-để-dịch (tap-to-translate) & chuẩn hóa hình thái đơn giản thuần Application (0 dependency DB/UI).
/// </summary>
public static partial class TapToTranslateTokenizer
{
    public sealed record SentenceToken(
        string DisplayText,
        string LookupKey,
        bool IsWord);

    [GeneratedRegex(@"([A-Za-z]+(?:'[A-Za-z]+)?|[^A-Za-z\s]+)", RegexOptions.Compiled)]
    private static partial Regex TokenRegex();

    public static IReadOnlyList<SentenceToken> TokenizeSentence(string? sentence)
    {
        if (string.IsNullOrWhiteSpace(sentence)) return Array.Empty<SentenceToken>();

        var result = new List<SentenceToken>();
        foreach (Match match in TokenRegex().Matches(sentence))
        {
            string raw = match.Value;
            bool isWord = char.IsLetter(raw[0]);
            result.Add(new SentenceToken(
                DisplayText: raw,
                LookupKey: isWord ? raw.ToLowerInvariant() : string.Empty,
                IsWord: isWord));
        }

        return result;
    }

    /// <summary>Câu để đọc: mỗi cụm giữa hai dấu cách là một ô chạm, giữ nguyên dấu câu và chữ số; khóa tra từ thì bỏ dấu câu.</summary>
    public static IReadOnlyList<SentenceToken> SplitForReading(string? sentence) =>
        (sentence ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(chunk =>
            {
                int start = 0, end = chunk.Length;
                while (start < end && !char.IsLetterOrDigit(chunk[start])) start++;
                while (end > start && !char.IsLetterOrDigit(chunk[end - 1])) end--;
                string core = chunk[start..end];
                bool isWord = core.Any(char.IsLetter);
                return new SentenceToken(chunk, isWord ? core.ToLowerInvariant() : string.Empty, isWord);
            })
            .ToList();

    /// <summary>
    /// Tra cứu từ điển thông minh: khớp chính xác trước, sau đó thử gốc từ (-s, -es, -ies, -ed, -ing).
    /// </summary>
    public static DictionaryLookupDto? LookupWord(
        string? rawWord,
        IReadOnlyDictionary<string, DictionaryLookupDto> dictionary)
    {
        if (string.IsNullOrWhiteSpace(rawWord) || dictionary.Count == 0) return null;

        string key = rawWord.Trim().Trim('.', ',', '!', '?', ';', ':', '"', '(', ')').ToLowerInvariant();
        if (string.IsNullOrEmpty(key)) return null;

        if (dictionary.TryGetValue(key, out var exact)) return exact;

        foreach (var candidate in GenerateBaseFormCandidates(key))
        {
            if (dictionary.TryGetValue(candidate, out var match)) return match;
        }

        return null;
    }

    public static IEnumerable<string> GenerateBaseFormCandidates(string lowerWord)
    {
        if (lowerWord.Length <= 3) yield break;

        if (lowerWord.EndsWith("ies", StringComparison.Ordinal) && lowerWord.Length > 4)
            yield return lowerWord[..^3] + "y";

        if (lowerWord.EndsWith("es", StringComparison.Ordinal) && lowerWord.Length > 4)
            yield return lowerWord[..^2];

        if (lowerWord.EndsWith('s') && !lowerWord.EndsWith("ss", StringComparison.Ordinal))
            yield return lowerWord[..^1];

        if (lowerWord.EndsWith("ied", StringComparison.Ordinal) && lowerWord.Length > 4)
            yield return lowerWord[..^3] + "y";

        if (lowerWord.EndsWith("ed", StringComparison.Ordinal) && lowerWord.Length > 4)
        {
            yield return lowerWord[..^2];
            yield return lowerWord[..^1]; // arrived -> arrive
        }

        if (lowerWord.EndsWith("ing", StringComparison.Ordinal) && lowerWord.Length > 5)
        {
            yield return lowerWord[..^3];
            yield return lowerWord[..^3] + "e"; // making -> make
        }
    }

    public static string FormatPackSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F2} MB";
    }
}
