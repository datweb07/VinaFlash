namespace VinaFlash.Domain.Enums;

/// <summary>Bậc càng cao số càng lớn: so sánh được bằng dấu lớn hơn.</summary>
public enum PlanTier
{
    Free = 0,
    Pro = 1,
    Max = 2
}

public enum PlanSource
{
    Purchase = 0,
    Trial = 1,
    AdminGrant = 2,

    /// <summary>Phần Pro còn lại được đổi sang Max khi nâng gói.</summary>
    Conversion = 3
}

/// <summary>Loại hàng của một gói bán bằng tiền. Đơn cũ mang giá trị 0 nên vẫn là kim cương.</summary>
public enum ProductKind
{
    Gems = 0,
    Plan = 1
}
