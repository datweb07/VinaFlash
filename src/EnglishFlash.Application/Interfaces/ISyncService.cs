using EnglishFlash.Application.DTOs;

namespace EnglishFlash.Application.Interfaces;

public interface ISyncService
{
    DateTime? LastSyncedAtUtc { get; }
    Task<SyncSummaryDto> SyncNowAsync(CancellationToken ct = default);
}
