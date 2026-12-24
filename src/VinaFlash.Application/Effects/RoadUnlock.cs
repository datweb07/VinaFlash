using VinaFlash.Application.Services;

namespace VinaFlash.Application.Effects;

/// <summary>Bài vừa được mở khóa khi quay về lộ trình: đường nối sáng dần, ổ khóa bật ra, nút nảy lên.</summary>
public static class RoadUnlock
{
    /// <summary>
    /// Vị trí nút vừa mở trong lộ trình mới, hoặc null nếu không có gì để diễn: lần mở đầu tiên, đổi khóa học,
    /// hoặc nhiều bài cùng mở một lúc (tải tiến độ từ máy khác về) thì hiện thẳng trạng thái mới.
    /// </summary>
    public static int? Find(IReadOnlyList<RoadNode> before, IReadOnlyList<RoadNode> after)
    {
        if (before.Count == 0 || before.Count != after.Count) return null;
        int? found = null;
        for (int i = 0; i < after.Count; i++)
        {
            if (before[i].Kind != after[i].Kind || before[i].LessonId != after[i].LessonId) return null;
            if (after[i].Kind != RoadNodeKind.Lesson || before[i].IsUnlocked || !after[i].IsUnlocked) continue;
            if (found is not null) return null;
            found = i;
        }

        return found;
    }
}
