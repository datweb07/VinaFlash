using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Identity;

public sealed class PasswordService : IPasswordService
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);
    public const int MaxAttempts = 5;
    public const int MaxCodesPerDay = 5;

    private readonly UserManager<AppUser> _users;
    private readonly AppDbContext _db;
    private readonly JwtTokenGenerator _tokens;
    private readonly IEmailSender _email;
    private readonly IDateTimeProvider _clock;

    public PasswordService(UserManager<AppUser> users, AppDbContext db, JwtTokenGenerator tokens,
        IEmailSender email, IDateTimeProvider clock)
    {
        _users = users;
        _db = db;
        _tokens = tokens;
        _email = email;
        _clock = clock;
    }

    public bool ResetAvailable => _email.IsConfigured;

    public async Task<Result<bool>> RequestResetAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        if (!ResetAvailable)
        {
            return Result<bool>.Failure("RESET_UNAVAILABLE", "Chức năng quên mật khẩu chưa được bật.");
        }

        var user = await _users.FindByEmailAsync((request.Email ?? string.Empty).Trim().ToLowerInvariant());
        if (user is null || user.IsLockedNow(_clock.UtcNow)) return Result<bool>.Success(true);

        var now = _clock.UtcNow;
        var recent = await _db.PasswordResetCodes.AsNoTracking()
            .Where(c => c.UserId == user.Id && c.CreatedAt > now.AddDays(-1))
            .Select(c => c.CreatedAt)
            .ToListAsync(ct);
        // Chống bấm liên tục làm ngập hộp thư và cạn hạn mức gửi thư; vẫn trả lời như bình thường
        if (recent.Count >= MaxCodesPerDay || recent.Any(at => at > now.AddMinutes(-1))) return Result<bool>.Success(true);

        await _db.PasswordResetCodes.Where(c => c.UserId == user.Id && c.UsedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAtUtc, now), ct);

        string code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        _db.PasswordResetCodes.Add(new PasswordResetCode
        {
            UserId = user.Id,
            CodeHash = Hash(user.Id, code),
            ExpiresAtUtc = now.Add(CodeLifetime),
            CreatedAt = now,
            UpdatedAt = now
        });
        await _db.SaveChangesAsync(ct);

        await _email.SendAsync(user.Email!, "Mã đặt lại mật khẩu VinaFlash",
            $"Mã của bạn là {code}. Mã dùng được trong 15 phút.\nNếu bạn không yêu cầu, hãy bỏ qua thư này.", ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> ResetAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        var wrong = Result<bool>.Failure("INVALID_CODE", "Mã không đúng hoặc đã hết hạn.");
        var user = await _users.FindByEmailAsync((request.Email ?? string.Empty).Trim().ToLowerInvariant());
        if (user is null || user.IsLockedNow(_clock.UtcNow)) return wrong;

        // Mật khẩu yếu thì báo ngay, không tốn lượt nhập mã
        var weak = await WeaknessAsync(user, request.NewPassword);
        if (weak is not null) return Result<bool>.Failure("WEAK_PASSWORD", weak);

        var now = _clock.UtcNow;
        var row = await _db.PasswordResetCodes.AsNoTracking()
            .Where(c => c.UserId == user.Id && c.UsedAtUtc == null && c.ExpiresAtUtc > now)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (row is null) return wrong;

        // Tăng lượt thử bằng một câu lệnh để các yêu cầu song song không vượt được giới hạn
        int counted = await _db.PasswordResetCodes.Where(c => c.Id == row.Id && c.Attempts < MaxAttempts && c.UsedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Attempts, c => c.Attempts + 1), ct);
        if (counted == 0 || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(row.CodeHash), Encoding.ASCII.GetBytes(Hash(user.Id, request.Code?.Trim() ?? string.Empty))))
        {
            return wrong;
        }

        int used = await _db.PasswordResetCodes.Where(c => c.Id == row.Id && c.UsedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAtUtc, now), ct);
        if (used == 0) return wrong;

        var token = await _users.GeneratePasswordResetTokenAsync(user);
        var reset = await _users.ResetPasswordAsync(user, token, request.NewPassword);
        if (!reset.Succeeded) return Result<bool>.Failure("RESET_FAILED", "Không đặt lại được mật khẩu. Hãy xin mã mới.");

        await SignOutEverywhereAsync(user.Id, ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<AuthResponse>> ChangeAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null) return Result<AuthResponse>.Failure("USER_NOT_FOUND", "Không tìm thấy người dùng.");

        if (!await _users.HasPasswordAsync(user))
        {
            return Result<AuthResponse>.Failure("NO_PASSWORD", "Bạn đang đăng nhập bằng Google nên chưa có mật khẩu. Muốn đặt thì đăng xuất rồi chọn Quên mật khẩu.");
        }

        var weak = await WeaknessAsync(user, request.NewPassword);
        if (weak is not null) return Result<AuthResponse>.Failure("WEAK_PASSWORD", weak);

        var changed = await _users.ChangePasswordAsync(user, request.CurrentPassword ?? string.Empty, request.NewPassword);
        if (!changed.Succeeded) return Result<AuthResponse>.Failure("WRONG_PASSWORD", "Mật khẩu hiện tại không đúng.");

        await SignOutEverywhereAsync(userId, ct);

        var now = _clock.UtcNow;
        var roles = (await _users.GetRolesAsync(user)).ToList();
        var (access, accessExpires) = _tokens.GenerateAccessToken(user, roles, now);
        var (refresh, hash, refreshExpires) = _tokens.GenerateRefreshToken(now);
        _db.RefreshTokens.Add(new RefreshToken { UserId = userId, TokenHash = hash, CreatedAt = now, ExpiresAt = refreshExpires });
        await _db.SaveChangesAsync(ct);

        return Result<AuthResponse>.Success(new AuthResponse(access, accessExpires, refresh, refreshExpires,
            new UserProfileDto(user.Id, user.Email ?? string.Empty, user.DisplayName, roles)));
    }

    public async Task SignOutEverywhereAsync(Guid userId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        await _db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        await _db.UserDeviceTokens.Where(t => t.UserId == userId && t.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsActive, false), ct);
    }

    private async Task<string?> WeaknessAsync(AppUser user, string? password)
    {
        foreach (var validator in _users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(_users, user, password ?? string.Empty);
            if (!result.Succeeded) return "Mật khẩu cần ít nhất 8 ký tự, có chữ hoa, chữ thường và số.";
        }

        return null;
    }

    private static string Hash(Guid userId, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{userId:N}:{code}")));
}
