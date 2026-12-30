using System.Text.Json;

namespace VinaFlash.Application.Speaking;

/// <summary>Một từ trong bản đọc: vị trí trong câu và lúc bắt đầu được đọc tới.</summary>
public readonly record struct VoiceWord(int Start, int Length, int Milliseconds);

public sealed record VoiceTake(string File, IReadOnlyList<VoiceWord> Words);

/// <summary>
/// Danh sách câu có sẵn tệp giọng đọc, do tools/voice/build.py viết ra. Tra theo nội dung chữ nên câu nào bị sửa trên trang quản trị
/// thì tự quay về giọng của máy.
/// </summary>
public sealed class VoiceBook
{
    /// <summary>Tốc độ dưới mức này là người học xin đọc chậm.</summary>
    public const double SlowBelow = 0.7;

    public static readonly VoiceBook Empty = new([]);

    private readonly Dictionary<string, Dictionary<string, VoiceTake>> _lines;

    private VoiceBook(Dictionary<string, Dictionary<string, VoiceTake>> lines) => _lines = lines;

    public int Count => _lines.Count;

    public IEnumerable<string> Files => _lines.Values.SelectMany(kinds => kinds.Values).Select(t => t.File);

    /// <summary>Mỗi dòng: "câu": {"n": [tệp, vị trí, độ dài, mili giây, ...]}. n đọc thường, s đọc chậm, g giọng Anh.</summary>
    public static async Task<VoiceBook> ReadAsync(Stream json, CancellationToken ct = default)
    {
        using var all = await JsonDocument.ParseAsync(json, cancellationToken: ct).ConfigureAwait(false);
        var lines = new Dictionary<string, Dictionary<string, VoiceTake>>();
        foreach (var line in all.RootElement.EnumerateObject())
        {
            var kinds = lines[line.Name] = [];
            foreach (var kind in line.Value.EnumerateObject())
            {
                var words = new List<VoiceWord>();
                for (int i = 1; i + 2 < kind.Value.GetArrayLength(); i += 3)
                    words.Add(new(kind.Value[i].GetInt32(), kind.Value[i + 1].GetInt32(), kind.Value[i + 2].GetInt32()));
                kinds[kind.Name] = new(kind.Value[0].GetString()!, words);
            }
        }

        return new(lines);
    }

    /// <summary>Bản đọc đúng câu, đúng vùng, đúng tốc độ; không có thì null và nơi gọi dùng giọng của máy.</summary>
    public VoiceTake? Find(string text, string language = "en-US", double rate = 1)
    {
        string? kind = rate < SlowBelow ? "s" : rate is < 0.85 or > 1.2 ? null : language.ToLowerInvariant() switch { "en-us" => "n", "en-gb" => "g", _ => null };
        if (kind == "s" && !language.Equals("en-US", StringComparison.OrdinalIgnoreCase)) return null;
        return kind is not null && _lines.TryGetValue(text.Trim().ToLowerInvariant(), out var kinds) ? kinds.GetValueOrDefault(kind) : null;
    }
}
