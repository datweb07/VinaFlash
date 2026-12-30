using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;

namespace VinaFlash.Application.Interfaces;

/// <param name="WebUrl">Địa chỉ trang web công khai (chính sách, xóa tài khoản); null khi chưa cấu hình.</param>
/// <param name="Google">Máy chủ đã có khóa đăng nhập Google; chưa có thì app ẩn nút.</param>
/// <param name="Switches">Công tắc của các tính năng thêm từ 1.5.0, theo mã trong LearnerFeatures.</param>
public sealed record AuthFeaturesDto(bool PasswordReset, string? WebUrl = null, VinaFlash.Application.Energy.EnergyRules? Energy = null,
    IReadOnlyDictionary<string, bool>? Switches = null, bool Google = false);
public sealed record ForgotPasswordRequest(string Email);
public sealed record ResetPasswordRequest(string Email, string Code, string NewPassword);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public interface IEmailSender
{
    /// <summary>False khi chưa cấu hình dịch vụ gửi thư: app phải ẩn chức năng cần email.</summary>
    bool IsConfigured { get; }

    Task<bool> SendAsync(string toEmail, string subject, string textBody, CancellationToken ct = default);
}

public interface IPasswordService
{
    bool ResetAvailable { get; }

    /// <summary>Luôn thành công khi đã cấu hình email, dù địa chỉ có tài khoản hay không.</summary>
    Task<Result<bool>> RequestResetAsync(ForgotPasswordRequest request, CancellationToken ct = default);

    Task<Result<bool>> ResetAsync(ResetPasswordRequest request, CancellationToken ct = default);

    /// <summary>Đổi mật khẩu, thu hồi mọi phiên cũ và cấp phiên mới cho thiết bị đang dùng.</summary>
    Task<Result<AuthResponse>> ChangeAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default);

    Task SignOutEverywhereAsync(Guid userId, CancellationToken ct = default);
}
