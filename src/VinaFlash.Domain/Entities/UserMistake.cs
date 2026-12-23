using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Sổ lỗi sai của từng người dùng: tự động thu thập câu làm sai;
/// người học cần trả lời đúng liên tiếp 3 lần (ConsecutiveCorrectCount >= 3) để đánh dấu đã khắc phục (IsResolved).
/// </summary>
public sealed class UserMistake : BaseEntity
{
    public const int RequiredConsecutiveCorrectToResolve = 3;

    public Guid UserId { get; set; }
    public Guid ExerciseId { get; set; }
    public Exercise? Exercise { get; set; }

    public SkillType Skill { get; set; }
    public string Topic { get; set; } = string.Empty;

    public int WrongCount { get; set; }
    public int ConsecutiveCorrectCount { get; set; }
    public bool IsResolved { get; set; }

    public DateTime LastWrongAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastPracticedAtUtc { get; set; }

    public void RecordWrong(DateTime utcNow)
    {
        WrongCount += 1;
        ConsecutiveCorrectCount = 0;
        IsResolved = false;
        LastWrongAtUtc = utcNow;
        LastPracticedAtUtc = utcNow;
        MarkUpdated(utcNow);
    }

    public void RecordCorrect(DateTime utcNow)
    {
        ConsecutiveCorrectCount += 1;
        if (ConsecutiveCorrectCount >= RequiredConsecutiveCorrectToResolve)
        {
            IsResolved = true;
        }
        LastPracticedAtUtc = utcNow;
        MarkUpdated(utcNow);
    }
}
