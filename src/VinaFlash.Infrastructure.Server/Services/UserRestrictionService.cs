using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class UserRestrictionService(AppDbContext db, IDateTimeProvider clock)
{
    public const string ErrorCode = "USER_BEHAVIOR_RESTRICTED";
    public const string Message = "Thao tác này đang bị hạn chế với tài khoản của bạn hoặc tài khoản liên quan. Bạn có thể liên hệ hỗ trợ để được xem xét.";

    public Task<bool> IsRestrictedAsync(Guid userId, RestrictedBehavior behavior, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        return db.UserBehaviorRestrictions.AsNoTracking().AnyAsync(r => r.UserId == userId && r.Behavior == behavior
            && r.RevokedAtUtc == null && r.StartsAtUtc <= now && (r.EndsAtUtc == null || r.EndsAtUtc > now), ct);
    }
}
