using System.Text.Json;

namespace VinaFlash.Application.Learner;

/// <summary>Mã công tắc và mã đếm lượt dùng của các tính năng thêm từ 1.5.0. Máy chủ và app dùng chung.</summary>
public static class LearnerFeatures
{
    public const string Teach = "learn.teach";
    public const string GrowingStory = "learn.stories";
    public const string RealEvent = "learn.events";
    public const string CanDo = "learn.cando";
    public const string Capture = "learn.capture";
    public const string FirstMinute = "learn.first";
    public const string HeardAs = "learn.heard";
    public const string RealEar = "learn.ear";
    public const string Comeback = "learn.comeback";
    public const string VoiceBox = "learn.voicebox";
    public const string TwoPlayers = "learn.pair";
    public const string MixedChat = "ai.mixed";

    public static readonly IReadOnlyList<string> All =
        [Teach, GrowingStory, RealEvent, CanDo, Capture, FirstMinute, HeardAs, RealEar, Comeback, VoiceBox, TwoPlayers, MixedChat];
}

/// <summary>Các loại dữ liệu riêng của người học, mỗi mục là một tài liệu JSON nhỏ. Không bao giờ có tệp ghi âm.</summary>
public static class LearnerKinds
{
    /// <summary>Quy tắc Nghé đã được dạy; khóa là mã quy tắc.</summary>
    public const string Rule = "rule";
    /// <summary>Nhật ký của Nghé; khóa là ngày.</summary>
    public const string Diary = "diary";
    /// <summary>Bài thi cuối tuần của Nghé; khóa là ngày đầu tuần.</summary>
    public const string Exam = "exam";
    /// <summary>Truyện đang đọc; khóa là mã truyện.</summary>
    public const string Story = "story";
    /// <summary>Chuyện thật sắp tới; khóa là mã ngẫu nhiên.</summary>
    public const string Event = "event";
    /// <summary>Việc làm được; khóa là mã việc.</summary>
    public const string CanDo = "cando";
    /// <summary>Từ mượn đã biết nghĩa; khóa là từ.</summary>
    public const string Word = "word";
    /// <summary>Kết quả nghe, máy nghe thành, trở lại; khóa do tính năng đặt.</summary>
    public const string Progress = "progress";

    /// <summary>Chỉ ở trên máy này, không bao giờ gửi đi.</summary>
    public const string Device = "device";

    /// <summary>Bản thu giọng: chỉ ở máy này, nhưng vẫn của riêng từng người khi dùng chung máy.</summary>
    public const string VoicePrefix = "voice-";

    public static readonly IReadOnlySet<string> Synced = new HashSet<string> { Rule, Diary, Exam, Story, Event, CanDo, Word, Progress };
}

public sealed record LearnerItemDto(string Kind, string Key, string Json, DateTime UpdatedAt, bool IsDeleted = false)
{
    public const int MaxKey = 80;
    public const int MaxJson = 8000;

    /// <summary>Máy chủ chỉ nhận loại đã biết, đủ ngắn và đúng là JSON.</summary>
    public bool IsValid()
    {
        if (!LearnerKinds.Synced.Contains(Kind) || Key is not { Length: > 0 and <= MaxKey } || Json is not { Length: > 0 and <= MaxJson }) return false;
        try
        {
            using var _ = JsonDocument.Parse(Json);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

/// <summary>Tổng số lần mở và số lần làm xong trong một ngày của một máy. Chỉ có số, không có nội dung.</summary>
public sealed record FeatureUseDto(string Feature, DateOnly Day, int Opened, int Finished);

public sealed record LearnerSyncRequest(DateTime? SinceUtc, IReadOnlyList<LearnerItemDto> Items, IReadOnlyList<FeatureUseDto>? Uses = null)
{
    public const int MaxItems = 400;
}

/// <param name="More">Còn mục chưa trả hết: app gọi tiếp với mốc mới.</param>
public sealed record LearnerSyncResponse(DateTime ServerTimeUtc, IReadOnlyList<LearnerItemDto> Items, bool More = false);
