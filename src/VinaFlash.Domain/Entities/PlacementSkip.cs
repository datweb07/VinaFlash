using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Bài được mở sẵn nhờ kiểm tra đầu vào. Không phải một lượt học: không tính vào số bài đã học, huy hiệu,
/// nhiệm vụ hay rương chương. Học thật bài đó thì có <see cref="LessonAttempt"/> riêng.
/// </summary>
public class PlacementSkip : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid LessonId { get; set; }
    public Lesson? Lesson { get; set; }
}
