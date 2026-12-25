using VinaFlash.Application.Validators;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Exercises;

/// <summary>Cách người học trả lời một câu.</summary>
public enum AnswerInput { Choice, Text, WordOrder, MatchPairs, Speaking }

/// <summary>
/// Nơi duy nhất quyết định một câu có làm được không và trả lời bằng cách nào.
/// Thêm dạng câu mới mà quên khai báo ở đây thì câu đó bị bỏ qua, không làm người học kẹt.
/// </summary>
public static class ExerciseInput
{
    public static AnswerInput? For(ExerciseType type) => type switch
    {
        ExerciseType.MultipleChoice or ExerciseType.ListenChoose => AnswerInput.Choice,
        ExerciseType.TranslateEnToVi or ExerciseType.TranslateViToEn or ExerciseType.FillBlank or ExerciseType.ListenAndType
            or ExerciseType.ErrorCorrection or ExerciseType.GuidedTranslation => AnswerInput.Text,
        ExerciseType.WordOrder => AnswerInput.WordOrder,
        ExerciseType.MatchPairs => AnswerInput.MatchPairs,
        ExerciseType.Speaking => AnswerInput.Speaking,
        _ => null
    };

    /// <summary>Dạng lạ (app cũ gặp nội dung mới) hoặc dữ liệu hỏng thì bỏ câu đó khỏi bài: không tính đúng, không tính sai.</summary>
    public static bool IsPlayable(ExerciseType type, string? payloadJson) =>
        For(type) is not null && ExercisePayloadValidator.Validate(type, payloadJson).IsValid;

    /// <summary>Trung tâm luyện tập không có bảng ghép cặp và micro; hai dạng đó chỉ có trong bài học và trang Nói theo mẫu.</summary>
    public static bool IsPracticable(ExerciseType type, string? payloadJson) =>
        For(type) is AnswerInput.Choice or AnswerInput.Text or AnswerInput.WordOrder && IsPlayable(type, payloadJson);
}
