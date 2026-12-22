using SQLite;

namespace VinaFlash.Infrastructure.Local.Persistence.Models;

/// <summary>
/// Bản sao cache số dư ví chính thức gần nhất từ server để hiển thị mượt khi offline.
/// </summary>
[Table("LocalWalletCache")]
public sealed class LocalWalletCacheRecord
{
    [PrimaryKey]
    public int SingletonId { get; set; } = 1;

    public int Coins { get; set; }
    public int Gems { get; set; }
    public int CoinsEarnedToday { get; set; }
    public int DailyCoinEarnCap { get; set; } = 120;
    public int StreakFreezeCount { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
