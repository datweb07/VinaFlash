namespace VinaFlash.Application.DTOs;

public record RegisterRequest(
    string Email,
    string Password,
    string DisplayName);

public record LoginRequest(
    string Email,
    string Password);

public record RefreshTokenRequest(
    string RefreshToken);

public record LogoutRequest(
    string RefreshToken);

public record UserProfileDto(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles);

public record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    UserProfileDto User,
    bool IsNew = false);

/// <param name="Code">Mã dùng một lần trình duyệt mang về app.</param>
/// <param name="Password">Chỉ cần khi email đã có tài khoản và đây là lần đầu nối với Google.</param>
public record GoogleSignInRequest(
    string Code,
    string Verifier,
    string? Password = null);
