// File được sinh từ design/tokens.json. Không sửa tay; chạy: python design/generate_tokens.py
namespace VinaFlash.Mobile.Components;

/// <summary>Thời lượng chuyển động.</summary>
public static class MotionTokens
{
    /// <summary>Nút nảy lên, đổi trạng thái ô (ms).</summary>
    public const double Quick = 120;
    /// <summary>Mở lớp phủ, bảng phản hồi (ms).</summary>
    public const double Standard = 220;
    /// <summary>Đóng lớp phủ (ms).</summary>
    public const double Exit = 160;
    /// <summary>Logo lúc mở app tan ra trang đầu (ms).</summary>
    public const double Launch = 400;
    /// <summary>Biểu tượng, số, huy hiệu xuất hiện (ms).</summary>
    public const double Emphasis = 420;
    /// <summary>Thanh tiến độ (ms).</summary>
    public const double Progress = 500;
    /// <summary>Màn ăn mừng ngắn nhất (ms).</summary>
    public const double CelebrateShort = 1200;
    /// <summary>Màn ăn mừng dài nhất (ms).</summary>
    public const double CelebrateLong = 2400;
    /// <summary>Độ trễ giữa các phần tử (ms).</summary>
    public const double Stagger = 60;
    /// <summary>Lắc ngang khi sai (ms).</summary>
    public const double Shake = 280;
    /// <summary>Câu cũ lùi ra (ms).</summary>
    public const double QuestionOut = 70;
    /// <summary>Câu mới trượt vào (ms).</summary>
    public const double QuestionIn = 165;
    /// <summary>Bảng phản hồi khi đúng (ms).</summary>
    public const double PanelRight = 150;
    /// <summary>Bảng phản hồi khi sai (ms).</summary>
    public const double PanelWrong = 170;
    /// <summary>Khung nhỏ mọc ra dưới nút bài (ms).</summary>
    public const double Popover = 120;
    /// <summary>Thanh tiến độ trong bài, vượt đà nhẹ (ms).</summary>
    public const double LessonBar = 260;
    /// <summary>Hạt năng lượng bay từ bình tới nút (ms).</summary>
    public const double Flight = 620;
    /// <summary>Hoạt họa chờ chạy tối đa chừng này rồi đứng yên cho đỡ pin (ms).</summary>
    public const double IdleRest = 20000;
    /// <summary>Mờ dần khi bật Giảm chuyển động (ms).</summary>
    public const double ReducedFade = 80;
    /// <summary>Thời gian toast tự ẩn (ms).</summary>
    public const double Toast = 2500;
    public const double EmphasisOvershoot = 1.5;
}

/// <summary>Khoảng cách, bo góc, cỡ chữ cho giao diện dựng bằng C#.</summary>
public static class DesignTokens
{
    public const double Space4 = 4;
    public const double Space8 = 8;
    public const double Space12 = 12;
    public const double Space16 = 16;
    public const double Space20 = 20;
    public const double Space24 = 24;
    public const double Space32 = 32;
    public const double RadiusLabel = 8;
    public const double RadiusSmall = 12;
    public const double RadiusCard = 16;
    public const double RadiusOverlay = 24;
    public const double RadiusRound = 999;
    public const double SizeBorder = 2;
    public const double SizePressDepth = 4;
    public const double SizeTouchTarget = 48;
    public const double FontDisplay = 28;
    public const double FontTitle = 22;
    public const double FontHeading = 17;
    public const double FontBody = 16;
    public const double FontLabel = 13;
    public const double FontCaption = 13;
}
