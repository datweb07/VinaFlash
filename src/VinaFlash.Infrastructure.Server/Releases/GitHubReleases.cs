using System.Text.Json;
using VinaFlash.Application.Common;

namespace VinaFlash.Infrastructure.Server.Releases;

/// <param name="Sha256">Mã kiểm tra tệp, null khi GitHub chưa tính cho tệp cũ.</param>
public sealed record ReleaseFile(string Name, string Url, long Size, string? Sha256, int Downloads);
public sealed record GitHubRelease(string Version, DateTime PublishedAtUtc, string? Notes, string PageUrl, IReadOnlyDictionary<string, IReadOnlyList<ReleaseFile>> Files);

/// <param name="IsComplete">Đã thấy hết danh sách. Chưa hết thì không được kết luận bản nào đã bị gỡ.</param>
public sealed record GitHubReleaseList(IReadOnlyList<GitHubRelease> Items, bool IsComplete);

public static class GitHubReleases
{
    private const int PageSize = 100;
    private static readonly string Address = $"https://api.github.com/repos/datweb07/VinaFlash/releases?per_page={PageSize}";

    /// <summary>Trả null khi GitHub không trả lời được hoặc trả lời không đọc được. Không ném lỗi.</summary>
    public static async Task<GitHubReleaseList?> FetchAsync(HttpClient http, CancellationToken ct)
    {
        try
        {
            http.Timeout = TimeSpan.FromSeconds(8);
            using var request = new HttpRequestMessage(HttpMethod.Get, Address);
            request.Headers.UserAgent.ParseAdd("VinaFlash-Api"); // GitHub từ chối yêu cầu không có tên
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var rows = json.RootElement.EnumerateArray().ToList();
            // Danh sách rỗng khó tin hơn là GitHub trục trặc, coi như chưa lấy được
            return rows.Count == 0 ? null : new GitHubReleaseList(rows.Select(Read).OfType<GitHubRelease>().ToList(), rows.Count < PageSize);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException
            || ex is TaskCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }

    private static GitHubRelease? Read(JsonElement row)
    {
        if (row.GetProperty("draft").GetBoolean() || row.GetProperty("prerelease").GetBoolean()) return null;
        if (row.GetProperty("tag_name").GetString()?.TrimStart('v', 'V') is not { Length: <= 32 } version || !AppVersion.IsValid(version)) return null;

        var files = row.GetProperty("assets").EnumerateArray()
            .Select(a => (Platform: AppPlatform.OfFile(a.GetProperty("name").GetString()), File: ReadFile(a)))
            .Where(a => a.Platform is not null && a.File is not null)
            .GroupBy(a => a.Platform!).ToDictionary(g => g.Key, g => (IReadOnlyList<ReleaseFile>)g.Select(a => a.File!).ToList());
        string? notes = Text(row, "body");
        return new GitHubRelease(version, row.GetProperty("published_at").GetDateTime().ToUniversalTime(), notes is { Length: > 20000 } ? notes[..20000] : notes,
            Text(row, "html_url") is { } page && IsGitHub(page) ? page : "", files);
    }

    private static ReleaseFile? ReadFile(JsonElement asset)
    {
        string url = asset.GetProperty("browser_download_url").GetString() ?? "";
        if (!IsGitHub(url)) return null;
        string? digest = Text(asset, "digest");
        return new ReleaseFile(asset.GetProperty("name").GetString()!, url, asset.GetProperty("size").GetInt64(),
            digest?.StartsWith("sha256:", StringComparison.Ordinal) == true ? digest["sha256:".Length..] : null,
            asset.TryGetProperty("download_count", out var count) && count.TryGetInt32(out int downloads) ? downloads : 0);
    }

    private static string? Text(JsonElement row, string name) =>
        row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString()?.Trim() is { Length: > 0 } text ? text : null;

    private static bool IsGitHub(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host == "github.com" && url.Length <= 500;
}
