using VinaFlash.Application.DTOs;

namespace VinaFlash.Application.Interfaces;

public interface ISyncService
{
    DateTime? LastSyncedAtUtc { get; }
    Task<SyncSummaryDto> SyncNowAsync(CancellationToken ct = default);
}
