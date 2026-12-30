using Microsoft.Extensions.Configuration;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Một tính năng tùy chọn: thiếu biến nào thì tính năng đó tự tắt, phần còn lại của app vẫn chạy.</summary>
public sealed record OptionalService(string Key, string Name, string Purpose, string[] Variables);

/// <summary>
/// Danh sách tính năng phụ thuộc biến môi trường. Dùng chung cho dòng nhật ký lúc khởi động và trang Sức khỏe hệ thống.
/// Giải thích từng biến nằm ở docs/BIEN_MOI_TRUONG.md.
/// </summary>
public static class ServiceCatalog
{
    public static readonly OptionalService[] Optional =
    [
        new("email", "Brevo", "Thư mã xác nhận, biên nhận nạp tiền", ["Email__BrevoApiKey", "Email__FromAddress"]),
        new("google", "Google", "Đăng nhập bằng Google trong app", ["Google__ClientId", "Google__ClientSecret"]),
        new("fcm", "Firebase FCM", "Thông báo đẩy tới điện thoại", ["Fcm__ServiceAccountJson"]),
        new("jobs", "Việc định kỳ", "Chốt giải đấu, nhắc học, đối soát tiền nạp", ["Jobs__Secret"]),
        new("payment", "Nạp kim cương", "Tạo đơn VietQR và nhận tiền", ["Payment__Enabled", "Payment__BankBin", "Payment__BankCode", "Payment__BankName", "Payment__AccountNumber", "Payment__AccountName", "Sepay__WebhookSecret"]),
        new("sepay", "SePay", "Đối soát khoản tiền bị lỡ", ["Sepay__ApiToken"]),
        new("r2", "Cloudflare R2", "Lưu ảnh và âm thanh", ["R2__AccountId", "R2__AccessKeyId", "R2__SecretAccessKey", "R2__BucketName", "R2__PublicBaseUrl"]),
        new("cloudinary", "Cloudinary", "Lưu ảnh, tự đổi cỡ và định dạng", ["Cloudinary__CloudName", "Cloudinary__ApiKey", "Cloudinary__ApiSecret"]),
        new("turnstile", "Cloudflare Turnstile", "Chặn bot ở các trang web", ["Turnstile__SecretKey"]),
        new("sentry", "Sentry", "Báo lỗi hệ thống", ["Sentry__Dsn"]),
        new("ai", "AI Gia sư", "Trả lời câu hỏi của người học", ["AiTutor__Provider", "AiTutor__ApiKey"]),
        new("web", "Trang web công khai", "Liên kết chính sách, xóa tài khoản trong app", ["Web__PublicUrl"])
    ];

    /// <summary>Tên các biến còn trống. Không bao giờ trả giá trị.</summary>
    public static IReadOnlyList<string> Missing(OptionalService service, IConfiguration configuration) =>
        service.Variables.Where(v => IsOff(configuration[v.Replace("__", ":")])).ToList();

    private static bool IsOff(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Trim() is "false" or "False" or "Fake";
}
