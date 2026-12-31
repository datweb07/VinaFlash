using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace VinaFlash.Infrastructure.Server.Identity;

public sealed class AuthService : IAuthService
{
    private readonly UserManager<AppUser> _userManager;
    private readonly AppDbContext _dbContext;
    private readonly JwtTokenGenerator _tokenGenerator;
    private readonly IDateTimeProvider _clock;

    public AuthService(
        UserManager<AppUser> userManager,
        AppDbContext dbContext,
        JwtTokenGenerator tokenGenerator,
        IDateTimeProvider clock)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _tokenGenerator = tokenGenerator;
        _clock = clock;
    }

    public async Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var existingUser = await _userManager.FindByEmailAsync(normalizedEmail);
        if (existingUser is not null)
        {
            return Result<AuthResponse>.Failure("EMAIL_EXISTS", "Email này đã được đăng ký.");
        }

        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = normalizedEmail,
            Email = normalizedEmail,
            DisplayName = request.DisplayName.Trim(),
            CreatedAt = _clock.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            var message = string.Join("; ", createResult.Errors.Select(e => e.Description));
            return Result<AuthResponse>.Failure("REGISTER_FAILED", message);
        }

        await _userManager.AddToRoleAsync(user, AppRoles.User);

        var authResponse = await IssueTokensAsync(user, ct);
        return Result<AuthResponse>.Success(authResponse);
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _userManager.FindByEmailAsync(normalizedEmail);
        if (user is null)
        {
            return Result<AuthResponse>.Failure("INVALID_CREDENTIALS", "Email hoặc mật khẩu không đúng.");
        }

        if (user.IsLockedNow(_clock.UtcNow))
        {
            return Result<AuthResponse>.Failure("ACCOUNT_LOCKED", user.LockMessage(isOwner: await _userManager.CheckPasswordAsync(user, request.Password)));
        }

        var validPassword = await _userManager.CheckPasswordAsync(user, request.Password);
        if (!validPassword)
        {
            return Result<AuthResponse>.Failure("INVALID_CREDENTIALS", "Email hoặc mật khẩu không đúng.");
        }

        user.LastActiveAt = _clock.UtcNow;
        var authResponse = await IssueTokensAsync(user, ct);
        return Result<AuthResponse>.Success(authResponse);
    }

    public async Task<Result<AuthResponse>> RefreshAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var incomingHash = JwtTokenGenerator.HashToken(request.RefreshToken);

        var existingToken = await _dbContext.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == incomingHash, ct);

        if (existingToken is null || existingToken.User is null)
        {
            return Result<AuthResponse>.Failure("INVALID_REFRESH_TOKEN", "Phiên đăng nhập không hợp lệ.");
        }

        if (existingToken.User.IsLockedNow(_clock.UtcNow))
        {
            return Result<AuthResponse>.Failure("ACCOUNT_LOCKED", existingToken.User.LockMessage(isOwner: true));
        }

        // Phát hiện tái sử dụng Refresh Token đã bị thu hồi (dấu hiệu bị đánh cắp token):
        // Thu hồi toàn bộ token đang hoạt động của user đó để buộc đăng nhập lại.
        if (existingToken.IsRevoked)
        {
            var activeUserTokens = await _dbContext.RefreshTokens
                .Where(rt => rt.UserId == existingToken.UserId && rt.RevokedAt == null)
                .ToListAsync(ct);

            foreach (var token in activeUserTokens)
            {
                token.RevokedAt = now;
            }

            await _dbContext.SaveChangesAsync(ct);
            return Result<AuthResponse>.Failure(
                "TOKEN_REUSE_DETECTED",
                "Phiên đăng nhập có dấu hiệu bất thường nên đã đăng xuất mọi thiết bị. Bạn đăng nhập lại nhé.");
        }

        if (existingToken.IsExpired(now))
        {
            return Result<AuthResponse>.Failure("REFRESH_TOKEN_EXPIRED", "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.");
        }

        // Rotation: cấp cặp token mới và vô hiệu hóa refresh token cũ
        var (plainNewRefresh, newHash, newRefreshExpires) = _tokenGenerator.GenerateRefreshToken(now);
        existingToken.RevokedAt = now;
        existingToken.ReplacedByTokenHash = newHash;

        _dbContext.RefreshTokens.Add(new RefreshToken
        {
            UserId = existingToken.UserId,
            TokenHash = newHash,
            CreatedAt = now,
            ExpiresAt = newRefreshExpires
        });

        await _dbContext.SaveChangesAsync(ct);

        var roles = (await _userManager.GetRolesAsync(existingToken.User)).ToList();
        var (accessToken, accessExpires) = _tokenGenerator.GenerateAccessToken(existingToken.User, roles, now);

        return Result<AuthResponse>.Success(new AuthResponse(
            AccessToken: accessToken,
            AccessTokenExpiresAt: accessExpires,
            RefreshToken: plainNewRefresh,
            RefreshTokenExpiresAt: newRefreshExpires,
            User: new UserProfileDto(
                existingToken.User.Id,
                existingToken.User.Email ?? string.Empty,
                existingToken.User.DisplayName,
                roles)));
    }

    public async Task<Result<bool>> RevokeAsync(string refreshToken, CancellationToken ct = default)
    {
        var hash = JwtTokenGenerator.HashToken(refreshToken);
        var token = await _dbContext.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == hash, ct);
        if (token is null || token.IsRevoked)
        {
            return Result<bool>.Success(true);
        }

        var now = _clock.UtcNow;
        token.RevokedAt = now;

        // GĐ14: Tự động hủy kích hoạt token thông báo đẩy khi đăng xuất để bảo vệ quyền riêng tư
        var activeDeviceTokens = await _dbContext.UserDeviceTokens
            .Where(d => d.UserId == token.UserId && d.IsActive)
            .ToListAsync(ct);

        foreach (var device in activeDeviceTokens)
        {
            device.IsActive = false;
            device.MarkUpdated(now);
        }

        await _dbContext.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<UserProfileDto>> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return Result<UserProfileDto>.Failure("USER_NOT_FOUND", "Không tìm thấy người dùng.");
        }

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        return Result<UserProfileDto>.Success(new UserProfileDto(
            user.Id,
            user.Email ?? string.Empty,
            user.DisplayName,
            roles));
    }

    internal async Task<AuthResponse> IssueTokensAsync(AppUser user, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var (accessToken, accessExpires) = _tokenGenerator.GenerateAccessToken(user, roles, now);
        var (plainRefresh, refreshHash, refreshExpires) = _tokenGenerator.GenerateRefreshToken(now);

        _dbContext.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            CreatedAt = now,
            ExpiresAt = refreshExpires
        });

        await _dbContext.SaveChangesAsync(ct);

        return new AuthResponse(
            AccessToken: accessToken,
            AccessTokenExpiresAt: accessExpires,
            RefreshToken: plainRefresh,
            RefreshTokenExpiresAt: refreshExpires,
            User: new UserProfileDto(user.Id, user.Email ?? string.Empty, user.DisplayName, roles));
    }
}
