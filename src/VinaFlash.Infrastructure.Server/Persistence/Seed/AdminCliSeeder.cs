using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using VinaFlash.Application.Common;
using VinaFlash.Infrastructure.Server.Identity;

namespace VinaFlash.Infrastructure.Server.Persistence.Seed;

/// <summary>
/// Tạo tài khoản Admin đầu tiên thông qua lệnh terminal (CLI) - tuyệt đối KHÔNG hard-code
/// email/mật khẩu trong mã nguồn và KHÔNG bao giờ ghi mật khẩu vào log.
/// </summary>
public static class AdminCliSeeder
{
    public static async Task<int> RunCliAsync(IServiceProvider services, string[] args)
    {
        string? email = GetArg(args, "--email") ?? Environment.GetEnvironmentVariable("Admin__Email");
        string? password = GetArg(args, "--password") ?? Environment.GetEnvironmentVariable("Admin__Password");
        string displayName = GetArg(args, "--display-name") ?? "Administrator";

        if (string.IsNullOrWhiteSpace(email))
        {
            Console.Write("Admin Email: ");
            email = Console.ReadLine()?.Trim();
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            Console.Write("Admin Password (ẩn khi gõ): ");
            password = ReadPasswordMasked();
            Console.WriteLine();
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            Console.Error.WriteLine("Thiếu email hoặc mật khẩu. Dùng: dotnet run --project src/VinaFlash.Api -- seed-admin --email <email> --password <password>");
            return 1;
        }

        await RoleSeeder.SeedRolesAsync(services);
        var (ok, message) = await EnsureAdminUserAsync(services, email, password, displayName);
        if (!ok)
        {
            Console.Error.WriteLine($"[seed-admin] Thất bại: {message}");
            return 1;
        }

        Console.WriteLine($"[seed-admin] {message}");
        return 0;
    }

    /// <summary>
    /// Tạo hoặc nâng quyền 1 tài khoản Admin. Không bao giờ log mật khẩu.
    /// </summary>
    public static async Task<(bool Success, string Message)> EnsureAdminUserAsync(
        IServiceProvider serviceProvider,
        string email,
        string password,
        string displayName = "Administrator")
    {
        using var scope = serviceProvider.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AdminCliSeeder");

        var existingAdmins = await userManager.GetUsersInRoleAsync(AppRoles.Admin);
        if (existingAdmins.Count > 0)
        {
            return (true, $"Hệ thống đã có {existingAdmins.Count} tài khoản Admin. Bỏ qua tạo mới để tránh ghi đè.");
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await userManager.FindByEmailAsync(normalizedEmail);

        if (user is null)
        {
            user = new AppUser
            {
                Id = Guid.NewGuid(),
                UserName = normalizedEmail,
                Email = normalizedEmail,
                EmailConfirmed = true,
                DisplayName = displayName.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                return (false, errors);
            }
        }

        if (!await userManager.IsInRoleAsync(user, AppRoles.Admin))
        {
            await userManager.AddToRoleAsync(user, AppRoles.Admin);
        }

        logger.LogInformation("Đã khởi tạo tài khoản Admin đầu tiên cho email {AdminEmail}.", normalizedEmail);
        return (true, $"Đã tạo tài khoản Admin đầu tiên cho '{normalizedEmail}'.");
    }

    private static string? GetArg(string[] args, string flag)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static string ReadPasswordMasked()
    {
        var chars = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (chars.Count > 0)
                {
                    chars.RemoveAt(chars.Count - 1);
                    Console.Write("\b \b");
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                chars.Add(key.KeyChar);
                Console.Write('*');
            }
        }

        return new string(chars.ToArray());
    }
}
