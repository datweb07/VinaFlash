using System.Text.Json;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public interface IAuditLogService
{
    Task RecordAsync(
        Guid actorUserId,
        string action,
        string entityType,
        string? entityId = null,
        object? metadata = null,
        string? ipAddress = null,
        CancellationToken ct = default);
}

public sealed class AuditLogService : IAuditLogService
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;

    public AuditLogService(AppDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task RecordAsync(
        Guid actorUserId,
        string action,
        string entityType,
        string? entityId = null,
        object? metadata = null,
        string? ipAddress = null,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var entry = new AuditLog
        {
            ActorUserId = actorUserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            MetadataJson = metadata is null ? null : JsonSerializer.Serialize(metadata),
            IpAddress = ipAddress,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.AuditLogs.Add(entry);
        await _db.SaveChangesAsync(ct);
    }
}
