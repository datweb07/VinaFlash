namespace VinaFlash.Domain.Enums;

/// <summary>Lý do một dòng trong sổ năng lượng. Lưu theo số: chỉ thêm vào cuối, không đổi thứ tự.</summary>
public enum EnergyReason
{
    LessonStart = 0,
    LessonRefund = 1,
    DailyRefill = 2,
    PracticeReward = 3,
    ComboBonus = 4,
    ShopRefill = 5,
    AdminGrant = 6,

    /// <summary>Muốn học mà không đủ. Số lượng luôn bằng 0, chỉ để biết luật có quá gắt không.</summary>
    RanOut = 7
}
