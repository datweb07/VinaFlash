namespace VinaFlash.Infrastructure.Server.Identity;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "VinaFlash.Api";
    public string Audience { get; set; } = "VinaFlash.Clients";

    /// <summary>
    /// Bắt buộc cấu hình qua User Secrets hoặc biến môi trường (tối thiểu 32 ký tự).
    /// </summary>
    public string SecretKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;
}
