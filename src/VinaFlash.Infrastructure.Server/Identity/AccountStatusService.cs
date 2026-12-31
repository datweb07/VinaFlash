using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Identity;

/// <summary>
/// JWT tự nó vẫn hợp lệ tới khi hết hạn, nên phải hỏi lại xem tài khoản còn được dùng không
/// (bị khóa, đã xóa). Kết quả được nhớ một phút để không thêm truy vấn cho mỗi yêu cầu.
/// </summary>
public interface IAccountStatusService
{
    Task<bool> CanUseAccountAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Mã đăng nhập ghi quyền lúc phát hành; người vừa bị hạ quyền không được dùng tiếp mã cũ.</summary>
    Task<bool> IsAdminAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Gọi ngay sau khi khóa, mở khóa, đổi quyền hoặc xóa tài khoản để có hiệu lực tức thì.</summary>
    void Invalidate(Guid userId);
}

public sealed class AccountStatusService : IAccountStatusService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);
    private readonly AppDbContext _db;
    private readonly IMemoryCache _cache;
    private readonly IDateTimeProvider _clock;
    private sealed record Status(bool Exists, bool Permanent, DateTimeOffset? End);

    public AccountStatusService(AppDbContext db, IMemoryCache cache, IDateTimeProvider clock)
    {
        _db = db;
        _cache = cache;
        _clock = clock;
    }

    public async Task<bool> CanUseAccountAsync(Guid userId, CancellationToken ct = default)
    {
        if (!_cache.TryGetValue(CacheKey(userId), out Status? status))
        {
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
            status = new Status(user is not null, user?.IsLocked ?? false, user?.LockoutEnd);
            _cache.Set(CacheKey(userId), status, CacheDuration);
        }
        return status!.Exists && !status.Permanent && !(status.End > _clock.UtcNow);
    }

    public async Task<bool> IsAdminAsync(Guid userId, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(AdminKey(userId), out bool _)) return true;

        bool admin = await (from ur in _db.UserRoles.AsNoTracking()
                            join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                            where ur.UserId == userId && r.Name == AppRoles.Admin
                            select r.Id).AnyAsync(ct);
        // Chỉ nhớ câu trả lời "có": người vừa được nâng quyền phải vào được ngay
        if (admin) _cache.Set(AdminKey(userId), true, CacheDuration);
        return admin;
    }

    public void Invalidate(Guid userId)
    {
        _cache.Remove(CacheKey(userId));
        _cache.Remove(AdminKey(userId));
    }

    private static string CacheKey(Guid userId) => $"account-status:{userId:N}";
    private static string AdminKey(Guid userId) => $"account-admin:{userId:N}";
}
