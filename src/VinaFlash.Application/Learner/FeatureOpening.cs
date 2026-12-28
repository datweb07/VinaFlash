namespace VinaFlash.Application.Learner;

/// <summary>Mở dần: ngày đầu chỉ vài thứ để người mới không ngợp. Trang "Xem tất cả" luôn có đủ.</summary>
public static class FeatureOpening
{
    private static readonly Dictionary<string, int> Days = new()
    {
        [LearnerFeatures.FirstMinute] = 0, [LearnerFeatures.Teach] = 0, [LearnerFeatures.GrowingStory] = 0,
        [LearnerFeatures.RealEvent] = 1, [LearnerFeatures.Capture] = 1, [LearnerFeatures.CanDo] = 1
    };

    /// <summary>Đã tới lúc tự hiện ở trang ngoài chưa.</summary>
    /// <param name="daysSinceStart">0 là ngày đầu. Người đã học từ bản cũ được coi như qua ngày đầu từ lâu.</param>
    public static bool IsShown(string feature, int daysSinceStart) => daysSinceStart >= Days.GetValueOrDefault(feature, 2);

    /// <summary>Công tắc từ máy chủ. Chưa từng nghe tin thì coi như bật, vì mọi thứ chạy được khi mất mạng.</summary>
    public static bool IsOn(IReadOnlyDictionary<string, bool>? switches, string feature) => switches is null || !switches.TryGetValue(feature, out bool on) || on;
}
