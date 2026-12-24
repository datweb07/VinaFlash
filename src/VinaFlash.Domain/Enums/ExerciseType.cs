namespace VinaFlash.Domain.Enums;

/// <summary>
/// Các loại bài tập trong trình phát bài học.
/// Speaking được định nghĩa sẵn để mở rộng về sau mà không phá vỡ schema.
/// </summary>
public enum ExerciseType
{
    MultipleChoice = 0,
    TranslateEnToVi = 1,
    TranslateViToEn = 2,
    WordOrder = 3,
    FillBlank = 4,
    ListenAndType = 5,
    ListenChoose = 6,
    MatchPairs = 7,
    Speaking = 8,
    ErrorCorrection = 9,
    GuidedTranslation = 10
}
