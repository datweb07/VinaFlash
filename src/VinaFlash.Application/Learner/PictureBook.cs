using System.Text.Json;

namespace VinaFlash.Application.Learner;

/// <summary>
/// Từ nào có tranh, do tools/pictures/build.py viết ra. Tranh vẽ theo nghĩa của khóa học, nên thẻ mang nghĩa khác thì không có tranh:
/// "right" là bên phải, còn thẻ tự tạo "right" nghĩa là đúng thì để trống.
/// </summary>
public sealed class PictureBook
{
    public static readonly PictureBook Empty = new([]);

    private readonly Dictionary<string, (string File, HashSet<string> Senses)> _words;

    private PictureBook(Dictionary<string, (string, HashSet<string>)> words) => _words = words;

    public IEnumerable<string> Files => _words.Values.Select(w => w.File);

    public static async Task<PictureBook> ReadAsync(Stream json, CancellationToken ct = default)
    {
        using var all = await JsonDocument.ParseAsync(json, cancellationToken: ct).ConfigureAwait(false);
        return new(all.RootElement.EnumerateObject().ToDictionary(w => w.Name, w => (w.Value[0].GetString()!, Senses(w.Value[1].GetString()!))));
    }

    public string? Find(string? word, string? meaning) =>
        word is not null && meaning is not null && _words.TryGetValue(word.Trim().ToLowerInvariant(), out var found) && found.Senses.Overlaps(Senses(meaning)) ? found.File : null;

    private static HashSet<string> Senses(string meaning) =>
        [.. meaning.ToLowerInvariant().Split([',', ';', '/', '(', ')'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
}
