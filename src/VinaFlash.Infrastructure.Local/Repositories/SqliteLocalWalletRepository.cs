using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Persistence.Models;

namespace VinaFlash.Infrastructure.Local.Repositories;

public sealed class SqliteLocalWalletRepository : ILocalWalletRepository
{
    private readonly LocalDbContext _dbContext;

    public SqliteLocalWalletRepository(LocalDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public event EventHandler<WalletDto>? WalletChanged;

    public async Task<WalletDto> GetCachedWalletAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var record = await conn.FindAsync<LocalWalletCacheRecord>(1).ConfigureAwait(false);
        if (record is null)
        {
            return new WalletDto(0, 0, 0, EconomyFormulaSettings.Default.DailyCoinEarnCap, 0, DateTime.UtcNow);
        }

        return new WalletDto(
            Coins: record.Coins,
            Gems: record.Gems,
            CoinsEarnedToday: record.CoinsEarnedToday,
            DailyCoinEarnCap: record.DailyCoinEarnCap > 0 ? record.DailyCoinEarnCap : EconomyFormulaSettings.Default.DailyCoinEarnCap,
            StreakFreezeCount: record.StreakFreezeCount,
            UpdatedAtUtc: DateTime.SpecifyKind(record.UpdatedAtUtc, DateTimeKind.Utc));
    }

    public async Task SaveSnapshotAsync(WalletDto wallet, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var record = new LocalWalletCacheRecord
        {
            SingletonId = 1,
            Coins = Math.Max(0, wallet.Coins),
            Gems = Math.Max(0, wallet.Gems),
            CoinsEarnedToday = Math.Max(0, wallet.CoinsEarnedToday),
            DailyCoinEarnCap = wallet.DailyCoinEarnCap > 0 ? wallet.DailyCoinEarnCap : EconomyFormulaSettings.Default.DailyCoinEarnCap,
            StreakFreezeCount = Math.Max(0, wallet.StreakFreezeCount),
            UpdatedAtUtc = wallet.UpdatedAtUtc.Kind == DateTimeKind.Utc ? wallet.UpdatedAtUtc : wallet.UpdatedAtUtc.ToUniversalTime()
        };

        await conn.InsertOrReplaceAsync(record).ConfigureAwait(false);
        WalletChanged?.Invoke(this, wallet);
    }
}
