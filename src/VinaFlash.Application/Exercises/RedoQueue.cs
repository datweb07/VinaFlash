namespace VinaFlash.Application.Exercises;

/// <summary>
/// Câu sai được làm lại ở cuối bài, theo đúng thứ tự đã sai. Điểm vẫn tính theo lần đầu nên làm lại chỉ để nhớ.
/// Mỗi câu làm lại tối đa <see cref="MaxTries"/> lần: không ai bị kẹt mãi ở một câu khó.
/// </summary>
public sealed class RedoQueue<T> where T : class
{
    public const int MaxTries = 2;

    private readonly Queue<T> _waiting = new();
    private readonly Dictionary<T, int> _tries = new(ReferenceEqualityComparer.Instance);

    public T? Current { get; private set; }
    public bool HasMore => _waiting.Count > 0;

    /// <summary>Số câu sai lần đầu mà làm lại đã đúng.</summary>
    public int Fixed { get; private set; }

    /// <summary>Số câu đã qua hẳn: làm lại đúng, hoặc đã hết lượt làm lại.</summary>
    public int Settled { get; private set; }

    public void Clear()
    {
        _waiting.Clear();
        _tries.Clear();
        Current = null;
        Fixed = Settled = 0;
    }

    /// <summary>Sai ở lượt đầu.</summary>
    public void Miss(T item)
    {
        if (_tries.TryAdd(item, 0)) _waiting.Enqueue(item);
    }

    public T? Next() => Current = _waiting.TryDequeue(out var item) ? item : null;

    /// <summary>Kết quả của lượt làm lại đang mở.</summary>
    public void Record(bool correct)
    {
        if (Current is not { } item) return;
        int tries = ++_tries[item];
        if (!correct && tries < MaxTries)
        {
            _waiting.Enqueue(item);
            return;
        }

        Settled++;
        if (correct) Fixed++;
    }

    /// <summary>Bỏ những câu không làm được lúc này (không nghe được, không nói được), kể cả câu đang mở.</summary>
    public void Drop(Func<T, bool> unwanted)
    {
        var kept = _waiting.Where(i => !unwanted(i)).ToList();
        Settled += _waiting.Count - kept.Count;
        _waiting.Clear();
        foreach (var item in kept) _waiting.Enqueue(item);
        if (Current is null || !unwanted(Current)) return;
        Settled++;
        Current = null;
    }
}
