using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.DTOs;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Tests.Integration;

public sealed record TestAccount(HttpClient Client, Guid Id, string Email, AuthResponse Auth);

internal static class TestAccounts
{
    public const string Password = "StrongPass123";

    public static async Task<TestAccount> CreateAccountAsync(this VinaFlashApiFactory factory, bool admin = false)
    {
        var client = factory.CreateClient();
        string email = $"gd1_{Guid.NewGuid():N}@vinaflash.vn";
        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, Password, "Người Học"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;

        if (admin)
        {
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            await users.AddToRoleAsync((await users.FindByIdAsync(auth.User.Id.ToString()))!, "Admin");
            var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, Password));
            auth = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return new TestAccount(client, auth.User.Id, email, auth);
    }

    public static async Task<T> WithDbAsync<T>(this VinaFlashApiFactory factory, Func<AppDbContext, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
