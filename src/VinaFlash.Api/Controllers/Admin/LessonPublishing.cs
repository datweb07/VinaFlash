using VinaFlash.Application.Validators;
using VinaFlash.Domain.Entities;

namespace VinaFlash.Api.Controllers.Admin;

/// <summary>Điều kiện để một bài tới tay người học. Trang Nội dung và trang Duyệt bài dùng chung.</summary>
internal static class LessonPublishing
{
    public static (string Title, string Detail)? Refusal(Lesson lesson)
    {
        if (lesson.Exercises.Count == 0) return ("EMPTY_LESSON", "Bài học phải có ít nhất 1 bài tập trước khi xuất bản.");
        foreach (var ex in lesson.Exercises)
        {
            var (isValid, error) = ExercisePayloadValidator.Validate(ex.Type, ex.PayloadJson);
            if (!isValid) return ("INVALID_EXERCISE", $"Bài tập '{ex.Prompt}' không hợp lệ: {error}");
        }

        return null;
    }
}
