using VinaFlash.Mobile.Resources.Strings;
using System.Reflection;

namespace VinaFlash.Mobile.Config;

/// <summary>
/// Đọc địa chỉ Backend API được tiêm tự động lúc build từ file .env (biến API_BASE_URL)
/// hoặc biến môi trường CI/CD - tuyệt đối không hard-code URL trong mã nguồn C#.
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
                AppStrings.ChuaCauHinhApiBaseUrl);
        }

        return value.Trim().TrimEnd('/');
    }
}
