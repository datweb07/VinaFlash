using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>
/// Nơi DUY NHẤT quyết định một tài khoản có bị giới hạn vì dưới 16 tuổi hay không (kết bạn, bảng tin, quà, tìm kiếm). AI có mức tuổi riêng, xem <see cref="AiAge"/>.
/// Luôn tính lại từ năm sinh, không dùng cờ IsUnder16 đã lưu, để người vừa đủ tuổi tự được mở lại.
/// </summary>
public interface IAgeGuard
{
    Task<bool> IsRestrictedAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Truy vấn con dùng trong Where(...) để loại người dưới 16 tuổi khỏi danh sách.</summary>
    IQueryable<Guid> RestrictedUserIds();
}

public sealed class AgeGuard : IAgeGuard
{
    public const string ErrorCode = "AGE_RESTRICTED";
    public const string Message =
        "Tính năng này tạm tắt với tài khoản dưới 16 tuổi để bảo vệ bạn. Bạn vẫn học bài và ôn thẻ đầy đủ nhé!";

    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;

    public AgeGuard(AppDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<bool> IsRestrictedAsync(Guid userId, CancellationToken ct = default)
    {
        var birthYear = await _db.UserPrivacyCompliances.AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => c.BirthYear)
            .FirstOrDefaultAsync(ct);
        return PrivacyAndModerationPolicy.EvaluateIsUnder16(birthYear, DateOnly.FromDateTime(_clock.UtcNow));
    }

    public IQueryable<Guid> RestrictedUserIds()
    {
        // Viết lại EvaluateIsUnder16 thành điều kiện SQL dịch được
        int year = _clock.UtcNow.Year;
        int minYear = year - PrivacyAndModerationPolicy.MinimumSocialAge;
        return _db.UserPrivacyCompliances
            .Where(c => c.BirthYear != null && (c.BirthYear > minYear || c.BirthYear < 1900))
            .Select(c => c.UserId);
    }
}

public enum AiAgeState { Unknown, TooYoung, Ok }

/// <summary>Điều khoản Gemini API không cho người dưới 18 tuổi dùng, nên AI chỉ mở cho người chắc chắn đủ tuổi.</summary>
public static class AiAge
{
    /// <summary>Chỉ biết năm sinh nên phải hơn đúng số tuổi một năm: người sinh tháng 12 thì gần hết năm mới đủ.</summary>
    public static AiAgeState Of(int? birthYear, int minimumAge, DateTime utcNow) =>
        birthYear is not { } year ? AiAgeState.Unknown
        : year < 1900 || year > utcNow.Year || utcNow.Year - year <= minimumAge ? AiAgeState.TooYoung
        : AiAgeState.Ok;
}
