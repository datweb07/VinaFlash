namespace VinaFlash.Application.Learner;

public sealed record WordSense(string Kind, string Meaning);

/// <param name="Word">Từ gốc tìm thấy, ví dụ tra "went" ra "go".</param>
public sealed record WordEntry(string Word, string? Phonetic, IReadOnlyList<WordSense> Senses)
{
    /// <summary>Nghĩa ngắn nhất để ghi lên thẻ.</summary>
    public string Short => Senses.Count == 0 ? "" : Senses[0].Meaning.Split(';')[0].Trim();
}

/// <summary>Từ điển Anh - Việt đóng kèm app, dùng được khi mất mạng.</summary>
public interface IWordLookup
{
    Task<WordEntry?> FindAsync(string? text, CancellationToken ct = default);
}
