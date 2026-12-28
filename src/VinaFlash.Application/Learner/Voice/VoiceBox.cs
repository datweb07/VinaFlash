using System.Globalization;

namespace VinaFlash.Application.Learner.Voice;

/// <summary>Thông tin của một bản thu. Tệp tiếng chỉ nằm trên máy này, không đồng bộ.</summary>
/// <param name="Slot">0, 30 hoặc 90: thu ở mốc nào.</param>
public sealed record VoiceClip(int Slot, string Day, string File)
{
    public DateOnly Date => DateOnly.ParseExact(Day, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}

public static class VoiceBox
{
    public const int Seconds = 20;
    public static readonly IReadOnlyList<int> Slots = [0, 30, 90];

    /// <summary>Cùng mấy câu này ở cả ba lần thu, để nghe ra khác nhau ở cách nói chứ không ở nội dung.</summary>
    public const string Script = "Hello! My name is ... I'm from ... I live with my family. I like ... I'm learning English because ...";

    /// <summary>Mốc đang chờ thu, null nếu chưa tới ngày hoặc đã đủ. Lỡ mốc 30 mà đã qua ngày 90 thì thu luôn mốc 90.</summary>
    public static int? Due(IReadOnlyList<VoiceClip> clips, DateOnly today)
    {
        if (clips.FirstOrDefault(c => c.Slot == 0) is not { } first) return 0;
        int days = today.DayNumber - first.Date.DayNumber;
        int slot = Slots.LastOrDefault(s => s > 0 && days >= s);
        return slot > 0 && clips.All(c => c.Slot < slot) ? slot : null;
    }

    /// <summary>Còn bao nhiêu ngày tới lần thu kế; null khi không còn lần nào hoặc đang chờ thu.</summary>
    public static int? DaysToNext(IReadOnlyList<VoiceClip> clips, DateOnly today)
    {
        if (clips.FirstOrDefault(c => c.Slot == 0) is not { } first || Due(clips, today) is not null) return null;
        int days = today.DayNumber - first.Date.DayNumber;
        int next = Slots.FirstOrDefault(s => s > days);
        return next == 0 ? null : next - days;
    }
}
