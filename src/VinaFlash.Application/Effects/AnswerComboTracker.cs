namespace VinaFlash.Application.Effects;

public enum AnswerOutcome { Correct, Almost, Wrong }

public enum ComboMoment
{
    None,
    /// <summary>Tròn 5 câu: thanh tiến độ rực lên, Flashy ló ra vỗ cánh.</summary>
    Five,
    /// <summary>Tròn 10 câu: vầng sáng quanh màn hình, Flashy bay ngang.</summary>
    Ten,
    /// <summary>15, 20, 25…: bản ngắn, không chiếm chỗ.</summary>
    Again,
    /// <summary>Vừa mất chuỗi: thanh tiến độ về xanh, không phạt gì thêm.</summary>
    Broken
}

/// <summary>Những gì cần kêu và cần diễn cho một câu vừa chấm.</summary>
public sealed record ComboStep(int Count, ComboMoment Moment, SoundEffect Sound, bool IsHot);

/// <summary>
/// Đếm số câu đúng liên tiếp trong một bài: đúng thì tăng, sai thì về 0, gần đúng thì giữ nguyên.
/// Chỉ để ăn mừng, không ảnh hưởng điểm.
/// </summary>
public sealed class AnswerComboTracker
{
    public const int HotFrom = 5;

    public int Count { get; private set; }

    public void Reset() => Count = 0;

    public ComboStep Record(AnswerOutcome outcome)
    {
        if (outcome == AnswerOutcome.Almost) return new(Count, ComboMoment.None, SoundEffect.Almost, Count >= HotFrom);
        if (outcome == AnswerOutcome.Wrong)
        {
            var moment = Count >= HotFrom ? ComboMoment.Broken : ComboMoment.None;
            Count = 0;
            return new(0, moment, SoundEffect.Wrong, false);
        }

        Count++;
        return Count switch
        {
            1 => new(1, ComboMoment.None, SoundEffect.Correct, false),
            2 => new(2, ComboMoment.None, SoundEffect.Correct2, false),
            3 => new(3, ComboMoment.None, SoundEffect.Correct3, false),
            4 => new(4, ComboMoment.None, SoundEffect.Correct4, false),
            5 => new(5, ComboMoment.Five, SoundEffect.Combo5, true),
            10 => new(10, ComboMoment.Ten, SoundEffect.Combo10, true),
            _ => new(Count, Count % 5 == 0 ? ComboMoment.Again : ComboMoment.None, SoundEffect.Correct5, true)
        };
    }
}

/// <summary>Tách đáp án chuẩn thành từng từ và đánh dấu từ người học gõ khác, để gạch chân đúng chỗ.</summary>
public static class AnswerDiff
{
    public static IReadOnlyList<(string Word, bool Differs)> Mark(string? typed, string expected)
    {
        var words = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var left = Split(typed).ToList();
        return [.. words.Select(word =>
        {
            int at = left.IndexOf(Clean(word));
            if (at < 0) return (word, Clean(word).Length > 0);
            left.RemoveRange(0, at + 1); // chỉ so tiếp từ sau chỗ vừa khớp, để từ sai thứ tự cũng bị đánh dấu
            return (word, false);
        })];
    }

    private static IEnumerable<string> Split(string? text) =>
        (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Clean).Where(w => w.Length > 0);

    private static string Clean(string word) =>
        new string([.. word.Normalize().Where(char.IsLetterOrDigit)]).ToLowerInvariant();
}
