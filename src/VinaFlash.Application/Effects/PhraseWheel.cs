namespace VinaFlash.Application.Effects;

/// <summary>Xoay vòng một danh sách câu: đi hết lượt mới lặp, và câu mở lượt mới không trùng câu vừa đọc.</summary>
public sealed class PhraseWheel(IReadOnlyList<string> phrases, Random? random = null)
{
    private readonly Random _random = random ?? Random.Shared;
    private readonly Queue<string> _left = new();
    private string? _last;

    /// <summary>Danh sách viết trong tệp chuỗi, cách nhau bằng dấu gạch đứng.</summary>
    public static PhraseWheel Parse(string joined) => new(joined.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    public string Next()
    {
        if (phrases.Count == 0) return string.Empty;
        if (_left.Count == 0)
        {
            var round = phrases.ToArray();
            _random.Shuffle(round);
            if (round.Length > 1 && round[0] == _last) (round[0], round[^1]) = (round[^1], round[0]);
            foreach (string phrase in round) _left.Enqueue(phrase);
        }

        return _last = _left.Dequeue();
    }
}
