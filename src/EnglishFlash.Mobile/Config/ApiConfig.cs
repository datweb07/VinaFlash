using System.Reflection;

namespace EnglishFlash.Mobile.Config;

/// <summary>
/// Đọc địa chỉ Backend API được tiêm tự động lúc build từ file .env (biến API_BASE_URL)
/// hoặc biến môi trường CI/CD — tuyệt đối không hard-code URL trong mã nguồn C#.
/// </summary>
public static class ApiConfig
{
    public static string BaseUrl { get; } = LoadBaseUrl();

    private static string LoadBaseUrl()
    {
        var value = typeof(ApiConfig).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => string.Equals(a.Key, "ApiBaseUrl", StringComparison.Ordinal))
            ?.Value;

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                "Chưa cấu hình API_BASE_URL trong file .env ở thư mục gốc (ví dụ: API_BASE_URL=https://your-service.onrender.com).");
        }

        return value.Trim().TrimEnd('/');
    }
}
