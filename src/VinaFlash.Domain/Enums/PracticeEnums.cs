namespace VinaFlash.Domain.Enums;

/// <summary>
/// 6 kỹ năng cốt lõi dùng để gắn thẻ ngân hàng câu hỏi và phân tích điểm yếu.
/// </summary>
public enum SkillType
{
    Vocabulary = 0,
    Grammar = 1,
    Listening = 2,
    Speaking = 3,
    Reading = 4,
    Writing = 5
}

/// <summary>
/// Khung tham chiếu trình độ châu Âu (CEFR).
/// </summary>
public enum CefrLevel
{
    A1 = 0,
    A2 = 1,
    B1 = 2,
    B2 = 3
}

/// <summary>
/// Chế độ của một phiên tự luyện tập.
/// </summary>
public enum PracticeMode
{
    SmartDaily = 0,
    BySkillAndTopic = 1,
    MistakeNotebook = 2
}
