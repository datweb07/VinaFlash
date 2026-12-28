using SQLite;

namespace VinaFlash.Infrastructure.Local.Persistence.Models;

/// <summary>Tài khoản đang sở hữu dữ liệu học trên máy; chưa có dòng nào nghĩa là dữ liệu của khách.</summary>
[Table("DeviceOwner")]
public sealed class DeviceOwnerRecord
{
    [PrimaryKey]
    public int Id { get; set; } = 1;

    public Guid UserId { get; set; }
}
