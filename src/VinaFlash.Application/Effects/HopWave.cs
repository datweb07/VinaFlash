namespace VinaFlash.Application.Effects;

/// <summary>Nhịp của làn sóng ô nhảy khi trả lời đúng: ô sau bật lên khi ô trước còn đang bay.</summary>
public static class HopWave
{
    /// <summary>Một ô nhún xuống, bật lên, đứng lại rồi rơi (ms).</summary>
    public const double Hop = 440;

    private const double Step = 45;
    private const double LongestLead = 520;

    /// <summary>Ô thứ <paramref name="index"/> chờ bao lâu mới nhảy. Câu dài thì các ô nhảy sát nhau hơn để cả làn sóng không quá một giây.</summary>
    public static double DelayOf(int index, int count) =>
        count <= 1 ? 0 : index * Math.Min(Step, LongestLead / (count - 1));

    /// <summary>Thời gian cả làn sóng chạy xong.</summary>
    public static double Total(int count) => count <= 0 ? 0 : DelayOf(count - 1, count) + Hop;
}

/// <summary>Thẻ từ nhớ liên tiếp thì tiếng cao dần, quên một thẻ thì về nốt đầu.</summary>
public sealed class RecallLadder
{
    private static readonly SoundEffect[] Notes = [SoundEffect.Recall1, SoundEffect.Recall2, SoundEffect.Recall3, SoundEffect.Recall4, SoundEffect.Recall5];

    public int Streak { get; private set; }

    public SoundEffect Next(bool remembered)
    {
        if (!remembered)
        {
            Streak = 0;
            return SoundEffect.Forget;
        }

        return Notes[Math.Min(Streak++, Notes.Length - 1)];
    }
}
