namespace VinaFlash.Application.AiTutor;

/// <summary>Các mốc thời gian của một lượt, tính bằng mili giây từ lúc máy chủ nhận được câu.</summary>
/// <param name="AskedMs">Bắt đầu gọi AI.</param>
/// <param name="FirstTextMs">AI trả chữ đầu tiên.</param>
/// <param name="FirstSayMs">Câu đầu tiên rời máy chủ.</param>
public sealed record AiTurnTimings(int AskedMs, int FirstTextMs, int FirstSayMs, int TotalMs, string Model, int Tries);

/// <summary>
/// Một mẩu trả lời gửi tới app, theo thứ tự: open, face, say (từng câu), meaning, fix, hint, word, done.
/// Hỏng sau khi đã có câu thì là error, phần đã đọc được vẫn giữ.
/// </summary>
public sealed record AiTutorStreamEvent(
    string Type,
    string? Text = null,
    int Index = 0,
    AiTutorCorrectionDto? Fix = null,
    AiTutorWordDto? Word = null,
    AiTutorTurnResponse? Turn = null,
    string? Code = null,
    AiTurnTimings? Timings = null)
{
    public const string Open = "open", Face = "face", Say = "say", Meaning = "meaning", FixType = "fix", Hint = "hint", WordType = "word", Done = "done", Error = "error";
}

/// <summary>Nơi nhận chữ của AI trong lúc nó còn đang viết.</summary>
public interface IAiTextSink
{
    /// <summary>Người học đã thấy ít nhất một câu, nên không được đổi mô hình nữa.</summary>
    bool HasShown { get; }
    /// <summary>Không cần thêm chữ nào nữa.</summary>
    bool IsStopped { get; }
    Task TextAsync(string text);
    /// <summary>AI đã viết xong. Nhả nốt dòng cuối.</summary>
    Task EndAsync();
    /// <summary>Mô hình trước hỏng khi chưa ai thấy gì: bỏ phần đã nhận, bắt đầu lại.</summary>
    void Restart();
}

public sealed record AiMemoryItemDto(Guid Id, string Text, DateTime CreatedAtUtc);

public sealed record AiMemoryDto(bool IsOn, int Max, IReadOnlyList<AiMemoryItemDto> Items);

public sealed record AiMemorySwitchRequest(bool IsOn);

/// <param name="FirstTextMedianMs">Trung vị thời gian tới chữ đầu tiên trong 24 giờ qua.</param>
public sealed record AiModelUsageDto(string Model, int Used, int DailyLimit, int MinuteLimit, int Fallbacks, int Calls, int? FirstTextMedianMs, int? TotalMedianMs, DateTime? RestUntilUtc);
