using System.Text;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Startup;

/// <summary>Thiếu cấu hình bắt buộc thì dừng ngay lúc khởi động, thay vì chạy rồi lỗi ở từng yêu cầu.</summary>
public static class StartupConfigurationGuard
{
    private const int MinSecretLength = 32;
    private static readonly string[] SampleSecretMarkers = ["CHANGE_ME", "ChangeThis_", "REPLACE_WITH"];

    public static void EnsureValid(IConfiguration configuration, IHostEnvironment environment)
    {
        var errors = FindErrors(configuration, environment.IsProduction());
        if (errors.Count == 0) return;

        throw new InvalidOperationException(
            "Không thể khởi động VinaFlash API vì thiếu hoặc sai cấu hình bắt buộc:" + Environment.NewLine +
            string.Join(Environment.NewLine, errors.Select(e => " - " + e)));
    }

    public static IReadOnlyList<string> FindErrors(IConfiguration configuration, bool isProduction)
    {
        var errors = new List<string>();

        // Không đưa giá trị vào thông báo: nhật ký không được chứa bí mật.
        var connection = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connection))
        {
            errors.Add("ConnectionStrings__DefaultConnection chưa được đặt.");
        }
        else if (ContainsSampleMarker(connection))
        {
            errors.Add("ConnectionStrings__DefaultConnection vẫn là giá trị mẫu. Hãy đặt qua User Secrets hoặc biến môi trường.");
        }

        var jwtSecret = configuration["Jwt:SecretKey"];
        if (string.IsNullOrWhiteSpace(jwtSecret))
        {
            errors.Add("Jwt__SecretKey chưa được đặt.");
        }
        else if (Encoding.UTF8.GetByteCount(jwtSecret) < MinSecretLength)
        {
            errors.Add($"Jwt__SecretKey phải dài ít nhất {MinSecretLength} ký tự.");
        }
        else if (isProduction && ContainsSampleMarker(jwtSecret))
        {
            errors.Add("Jwt__SecretKey vẫn là giá trị mẫu, ai đọc mã nguồn cũng biết. Hãy tạo chuỗi ngẫu nhiên mới.");
        }

        var jobSecret = configuration["Jobs:Secret"];
        if (!string.IsNullOrWhiteSpace(jobSecret) && Encoding.UTF8.GetByteCount(jobSecret) < MinSecretLength)
        {
            errors.Add($"Jobs__Secret phải dài ít nhất {MinSecretLength} ký tự (hoặc bỏ trống để tắt việc định kỳ).");
        }

        return errors;
    }

    /// <summary>Mỗi tính năng đang tắt một dòng, để nhìn nhật ký là biết còn thiếu gì. Chỉ in tên biến.</summary>
    public static void LogDisabledServices(IConfiguration configuration, ILogger logger)
    {
        foreach (var service in ServiceCatalog.Optional)
        {
            var missing = ServiceCatalog.Missing(service, configuration);
            if (missing.Count > 0) logger.LogInformation("Tính năng {Service} đang tắt, chưa đặt: {Missing}", service.Name, string.Join(", ", missing));
        }
    }

    private static bool ContainsSampleMarker(string value) =>
        SampleSecretMarkers.Any(m => value.Contains(m, StringComparison.OrdinalIgnoreCase));
}
