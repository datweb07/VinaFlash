namespace VinaFlash.Domain.Entities;

/// <summary>
/// Một mẩu dữ liệu riêng của người học: trí nhớ của Nghé, truyện đang đọc, chuyện thật, sổ làm được.
/// Bản sửa sau thắng theo <see cref="UpdatedAt"/> của máy người học; <see cref="ReceivedAt"/> là giờ máy chủ, dùng làm mốc kéo về.
/// </summary>
public sealed class LearnerItem
{
    public Guid UserId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Json { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; }
    public DateTime ReceivedAt { get; set; }
    public bool IsDeleted { get; set; }
}

/// <summary>Đếm lượt dùng tính năng theo ngày. Không ghi người học gõ hay nói gì.</summary>
public sealed class FeatureUse
{
    public Guid UserId { get; set; }
    public string Feature { get; set; } = string.Empty;
    public DateOnly Day { get; set; }
    public int Opened { get; set; }
    public int Finished { get; set; }
}
