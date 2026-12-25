using VinaFlash.Application.Exercises;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.ViewModels;

/// <summary>Một câu điền từ đang làm: từ nào nằm ở chỗ trống nào. Dùng chung cho bài học và luyện tập.</summary>
public sealed class BlankFill
{
    private readonly WordTokenItem?[] _slots;
    private readonly string[] _typed;

    public BlankFill(FillBlankPayload payload)
    {
        Sentence = BlankSentence.Parse(payload.SentenceWithBlank);
        Bank = Sentence.Show(payload.Choices).Select((word, i) => new WordTokenItem { Id = i, Word = word }).ToList();
        _slots = new WordTokenItem?[Sentence.BlankCount];
        _typed = Enumerable.Repeat(string.Empty, Sentence.BlankCount).ToArray();
    }

    public BlankSentence Sentence { get; }
    public IReadOnlyList<WordTokenItem> Bank { get; }

    /// <summary>Không có lựa chọn thì gõ thẳng vào chỗ trống.</summary>
    public bool IsTyping => Bank.Count == 0;

    public AnswerOptionState State { get; private set; } = AnswerOptionState.Default;
    public bool IsLocked => State != AnswerOptionState.Default;

    /// <summary>Chỗ trống vừa đổi từ.</summary>
    public event Action? Changed;

    public event Action? Graded;

    public WordTokenItem? this[int blank] => _slots[blank];
    public string Word(int blank) => IsTyping ? _typed[blank] : _slots[blank] is { } token ? Sentence.Show(blank, token.Word) : string.Empty;
    public bool IsComplete => _slots.Length > 0 && Enumerable.Range(0, _slots.Length).All(i => !string.IsNullOrWhiteSpace(Word(i)));
    public string Answer => BlankSentence.Join(Enumerable.Range(0, _slots.Length).Select(i => Word(i).Trim()));

    /// <summary>Chỗ trống kế tiếp để điền; đầy cả rồi thì đổi từ ở chỗ cuối.</summary>
    public int NextBlank => Math.Max(0, Array.IndexOf(_slots, null) is var empty and >= 0 ? empty : _slots.Length - 1);

    public void Put(int blank, WordTokenItem token)
    {
        if (IsLocked || token.IsSelected) return;
        Take(blank, quiet: true);
        _slots[blank] = token;
        token.IsSelected = true;
        Changed?.Invoke();
    }

    public void Take(int blank, bool quiet = false)
    {
        if (IsLocked || _slots[blank] is not { } token) return;
        _slots[blank] = null;
        token.IsSelected = false;
        if (!quiet) Changed?.Invoke();
    }

    public void Type(int blank, string? text)
    {
        if (IsLocked) return;
        _typed[blank] = text ?? string.Empty;
        Changed?.Invoke();
    }

    public void Grade(bool accepted)
    {
        State = accepted ? AnswerOptionState.Correct : AnswerOptionState.Wrong;
        Graded?.Invoke();
    }
}
