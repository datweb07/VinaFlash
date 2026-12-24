using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Identity;

/// <summary>
/// JWT tự nó vẫn hợp lệ tới khi hết hạn, nên phải hỏi lại xem tài khoản còn được dùng không
/// (bị khóa, đã xóa). Kết quả được nhớ một phút để không thêm truy vấn cho mỗi yêu cầu.
/// </summary>
public interface IAccountStatusService
{
    Task<bool> CanUseAccountAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Gọi ngay sau khi khóa, mở khóa hoặc xóa tài khoản để có hiệu lực tức thì.</summary>
    void Invalidate(Guid userId);
}

public sealed class AccountStatusService : IAccountStatusService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);
    private readonly AppDbContext _db;
    private readonly IMemoryCache _cache;

    public AccountStatusService(AppDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<bool> CanUseAccountAsync(Guid userId, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(CacheKey(userId), out bool cached)) return cached;

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        bool canUse = user is not null && !user.IsLockedNow();
        _cache.Set(CacheKey(userId), canUse, CacheDuration);
        return canUse;
    }

    public void Invalidate(Guid userId) => _cache.Remove(CacheKey(userId));

    private static string CacheKey(Guid userId) => $"account-status:{userId:N}";
}
