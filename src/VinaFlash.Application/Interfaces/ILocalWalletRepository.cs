using VinaFlash.Application.Economy;

namespace VinaFlash.Application.Interfaces;

/// <summary>
/// Cache cục bộ số dư Ví (Xu, Kim cương, Khiên bảo vệ chuỗi) trên SQLite.
/// Chỉ dùng để hiển thị nhanh khi offline; số dư chính thức luôn đến từ Server.
/// </summary>
public interface ILocalWalletRepository
{
    event EventHandler<WalletDto>? WalletChanged;

    Task<WalletDto> GetCachedWalletAsync(CancellationToken ct = default);
    Task SaveSnapshotAsync(WalletDto wallet, CancellationToken ct = default);
}
