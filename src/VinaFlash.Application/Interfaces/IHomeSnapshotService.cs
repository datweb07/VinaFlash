using VinaFlash.Application.DTOs;

namespace VinaFlash.Application.Interfaces;

/// <summary>Số liệu trang chủ: hiện ngay bản lưu trong máy, cập nhật ngầm từ máy chủ.</summary>
public interface IHomeSnapshotService
{
    event EventHandler<HomeDto?>? Changed;
    Task<HomeDto?> GetCachedAsync(CancellationToken ct = default);
    /// <summary>Gọi máy chủ nếu bản lưu đã cũ (hoặc <paramref name="force"/>). Khách hay mất mạng thì trả bản lưu.</summary>
    Task<HomeDto?> RefreshAsync(bool force = false, CancellationToken ct = default);
    Task ClearAsync(CancellationToken ct = default);
}
