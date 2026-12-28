using System.Reflection;
using System.Text.Json;

namespace VinaFlash.Application.Learner;

/// <summary>Đọc các tệp nội dung đóng kèm app (thư mục Content).</summary>
public static class ContentFile
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Text(string name)
    {
        var assembly = Assembly.GetExecutingAssembly();
        string full = assembly.GetManifestResourceNames().Single(n => n.EndsWith(".Content." + name, StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(full)!);
        return reader.ReadToEnd();
    }

    public static T Json<T>(string name) => JsonSerializer.Deserialize<T>(Text(name), Options)!;
}

/// <summary>Đưa một từ tiếng Anh về dạng gốc: went thành go, shirts thành shirt. Đủ dùng cho từ thông dụng, không thay từ điển.</summary>
public static class WordForms
{
    private static readonly (string End, string Put)[] Endings =
    [
        ("'s", ""), ("ies", "y"), ("es", ""), ("es", "e"), ("s", ""), ("ied", "y"), ("ed", ""), ("ed", "e"), ("ing", ""), ("ing", "e"),
        ("ier", "y"), ("iest", "y"), ("er", ""), ("er", "e"), ("est", ""), ("est", "e"), ("ily", "y"), ("ly", "")
    ];

    private static readonly Dictionary<string, string> Irregular = Load();

    private static Dictionary<string, string> Load()
    {
        var map = new Dictionary<string, string>();
        foreach (string line in ContentFile.Text("word-forms.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line[0] == '#') continue;
            string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (string form in words.Skip(1)) map.TryAdd(form, words[0]);
        }

        return map;
    }

    public static string Normalize(string? word) => (word ?? "").Trim().Trim('.', ',', '!', '?', ';', ':', '"', '“', '”', '(', ')', '[', ']', '…').Replace('’', '\'').ToLowerInvariant();

    /// <summary>"bảy" thành "bay", để so tên người giữa hai thứ tiếng.</summary>
    public static string WithoutMarks(string text) => string.Concat(text.Replace('đ', 'd').Normalize(System.Text.NormalizationForm.FormD)
        .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark));

    /// <summary>Chính từ đó rồi các dạng gốc có thể có, cái chắc nhất đứng trước.</summary>
    public static IEnumerable<string> Candidates(string word)
    {
        word = Normalize(word);
        if (word.Length == 0) yield break;
        yield return word;
        if (Irregular.TryGetValue(word, out string? known)) yield return known;
        foreach (var (end, put) in Endings)
        {
            if (!word.EndsWith(end, StringComparison.Ordinal) || word.Length - end.Length < 2) continue;
            string stem = word[..^end.Length] + put;
            yield return stem;
            // shopping, stopped: bỏ phụ âm gấp đôi
            if (put.Length == 0 && stem.Length > 3 && stem[^1] == stem[^2]) yield return stem[..^1];
        }
    }

    public static bool IsIn(IReadOnlySet<string> words, string word) => Candidates(word).Any(words.Contains);

    public static IEnumerable<string> Split(string text) =>
        text.Split([' ', '-', '\n', '\t', '/'], StringSplitOptions.RemoveEmptyEntries).Select(Normalize).Where(w => w.Length > 0 && w.Any(char.IsLetter));
}
