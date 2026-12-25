using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Avatar;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Tra ảnh đại diện của nhiều người trong một truy vấn; ai chưa tự chọn thì dùng ảnh mặc định ổn định theo mã.</summary>
internal static class AvatarLookup
{
    public static async Task<Func<Guid, AvatarConfigDto>> LoadAvatarsAsync(this AppDbContext db, IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        var saved = await db.UserAvatars.AsNoTracking()
            .Where(a => userIds.Contains(a.UserId))
            .ToDictionaryAsync(a => a.UserId, ct);

        return id => saved.TryGetValue(id, out var a)
            ? new AvatarConfigDto(a.BackgroundCode, a.BodyCode, a.FaceCode, a.HairCode, a.HatCode, a.AccessoryCode, a.FrameCode)
            : AvatarDefaults.For(id);
    }
}
