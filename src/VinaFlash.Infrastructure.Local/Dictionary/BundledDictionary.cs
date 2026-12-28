using System.IO.Compression;
using System.Reflection;
using VinaFlash.Application.Learner;

namespace VinaFlash.Infrastructure.Local.Dictionary;

/// <summary>Đọc en-vi.tsv.gz (dựng bằng tools/dictionary/build.py). Chỉ mở khi tra lần đầu, tốn dưới nửa giây rồi nằm trong bộ nhớ.</summary>
public sealed class BundledDictionary : IWordLookup
{
    // Tiếng Anh luôn viết hoa các từ này. "may" và "march" bỏ ra vì còn nghĩa thường
    private static readonly HashSet<string> Capitalized =
    [
        "monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday", "january", "february", "april", "june", "july", "august", "september",
        "october", "november", "december", "christmas", "english", "vietnam", "vietnamese", "french", "chinese", "japanese", "korean", "spanish", "british", "european",
        "african", "american", "german", "irish", "latin", "russian", "italian", "mexican", "dutch", "swiss", "indian", "japan", "korea", "china", "france", "germany",
        "england", "australia", "italy", "russia", "canada", "america", "india", "asia", "europe", "christian", "catholic", "atlantic"
    ];

    private readonly Lazy<Task<Dictionary<string, string>>> _lines = new(() => Task.Run(Load));

    private static Dictionary<string, string> Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        string name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("en-vi.tsv.gz", StringComparison.Ordinal));
        using var reader = new StreamReader(new GZipStream(assembly.GetManifestResourceStream(name)!, CompressionMode.Decompress));
        var lines = new Dictionary<string, string>(11000);
        while (reader.ReadLine() is { } line)
        {
            int tab = line.IndexOf('\t');
            if (tab > 0) lines[line[..tab]] = line[(tab + 1)..];
        }

        return lines;
    }

    public async Task<WordEntry?> FindAsync(string? text, CancellationToken ct = default)
    {
        string word = WordForms.Normalize(text);
        if (word.Length is 0 or > 40) return null;
        var lines = await _lines.Value.WaitAsync(ct).ConfigureAwait(false);
        foreach (string candidate in WordForms.Candidates(word))
        {
            string key = lines.TryGetValue("=" + candidate, out string? basis) ? basis : candidate;
            if (lines.TryGetValue(key, out string? line)) return Parse(key, line);
        }

        return null;
    }

    private static WordEntry Parse(string word, string line)
    {
        string[] cells = line.Split('\t');
        return new WordEntry(Capitalized.Contains(word) ? char.ToUpperInvariant(word[0]) + word[1..] : word, cells[0].Length == 0 ? null : cells[0],
            cells.Skip(1).Select(c => c.Split('|', 2)).Where(p => p.Length == 2).Select(p => new WordSense(p[0], p[1])).ToList());
    }
}
