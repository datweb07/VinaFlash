using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using VinaFlash.Application.Common;

namespace VinaFlash.Api.Controllers;

/// <summary>Cho app biết đã có bản mới chưa. Hỏi GitHub Releases mỗi giờ tối đa một lần.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/app")]
public sealed class AppController : ControllerBase
{
    private const string LatestRelease = "https://api.github.com/repos/datweb07/VinaFlash/releases/latest";

    [HttpGet("latest")]
    public async Task<IActionResult> Latest([FromServices] IMemoryCache cache, [FromServices] IHttpClientFactory clients,
        [FromServices] IConfiguration configuration, CancellationToken ct)
    {
        var release = await cache.GetOrCreateAsync("latest-release-files", async entry =>
        {
            Release? found = await FetchAsync(clients.CreateClient(), ct);
            entry.AbsoluteExpirationRelativeToNow = found is null ? TimeSpan.FromMinutes(10) : TimeSpan.FromHours(1);
            return found;
        });
        string? web = configuration["Web:PublicUrl"]?.Trim().TrimEnd('/');
        return Ok(new LatestAppDto(release?.Version, string.IsNullOrEmpty(web) ? null : $"{web}/download", release?.Platforms));
    }

    private sealed record Release(string Version, IReadOnlyList<string> Platforms);

    private static async Task<Release?> FetchAsync(HttpClient http, CancellationToken ct)
    {
        try
        {
            http.Timeout = TimeSpan.FromSeconds(8);
            using var request = new HttpRequestMessage(HttpMethod.Get, LatestRelease);
            request.Headers.UserAgent.ParseAdd("VinaFlash-Api"); // GitHub từ chối yêu cầu không có tên
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (json.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v') is not { Length: > 0 } version) return null;
            // App chỉ báo bản mới khi có tệp cho đúng nền tảng của mình
            var files = json.RootElement.GetProperty("assets").EnumerateArray().Select(a => a.GetProperty("name").GetString());
            return new Release(version, AppPlatform.OfFiles(files));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }
}
