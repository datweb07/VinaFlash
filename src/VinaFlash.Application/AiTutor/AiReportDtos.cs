using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.AiTutor;

/// <summary>Báo một câu AI viết. Trò chuyện thì chỉ cần mã tin nhắn, máy chủ tự lấy nội dung; lời giải thích trong bài học thì gửi kèm câu đã đọc.</summary>
/// <param name="ExerciseId">Câu trong bài học đang được giải thích.</param>
/// <param name="Text">Lời giải thích đang hiện, chỉ dùng cùng <paramref name="ExerciseId"/>.</param>
/// <param name="Asked">Điều người học vừa hỏi hoặc vừa trả lời, chỉ dùng cùng <paramref name="ExerciseId"/>.</param>
public sealed record CreateAiReportRequest(
    AiReportReason Reason,
    Guid? MessageId = null,
    Guid? ExerciseId = null,
    string? Text = null,
    string? Asked = null);

public sealed record AiReportReceiptDto(Guid Id);
