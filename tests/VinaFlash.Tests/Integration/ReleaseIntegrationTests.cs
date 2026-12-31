using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Api.Controllers;
using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Releases;

namespace VinaFlash.Tests.Integration;

/// <summary>GitHub giả: trả danh sách bản do test đặt, hoặc giả vờ sập.</summary>
public sealed class FakeGitHub : HttpMessageHandler
{
    public List<(string Version, string[] Files)> Releases { get; } = [];
    public bool IsDown { get; set; }
    public int Calls { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        if (IsDown) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
        var rows = Releases.Select((r, i) => new
        {
            tag_name = "v" + r.Version,
            draft = false,
            prerelease = false,
            published_at = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(-i),
            body = $"Có gì mới ở {r.Version}",
            html_url = $"https://github.com/datweb07/VinaFlash/releases/tag/v{r.Version}",
            assets = r.Files.Select(f => new { name = f, browser_download_url = $"https://github.com/datweb07/VinaFlash/releases/download/v{r.Version}/{f}", size = 1000, digest = "sha256:abc", download_count = 5 })
        }).ToList();
        object body = request.RequestUri!.AbsolutePath.EndsWith("/latest", StringComparison.Ordinal) ? rows[0] : rows;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") });
    }
}

public sealed class ReleaseApiFactory : EnergyApiFactory
{
    public FakeGitHub GitHub { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services => services.AddHttpClient(string.Empty).ConfigurePrimaryHttpMessageHandler(() => GitHub).SetHandlerLifetime(Timeout.InfiniteTimeSpan));
    }
}

public sealed class ReleaseIntegrationTests : IAsyncLifetime
{
    private const string Reason = "Bản này bị lỗi";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly ReleaseApiFactory _factory = new();
    private HttpClient _app = null!;
    private TestAccount _admin = null!;

    /// <summary>Đúng những trường app 1.4.1 và app đời đầu đọc.</summary>
    private sealed record LatestIn141(string? Version, string? DownloadUrl, IReadOnlyList<string>? Platforms = null);
    private sealed record LatestInFirstApps(string? Version, string? DownloadUrl);

    public async Task InitializeAsync()
    {
        await _factory.InitializeAsync();
        _app = _factory.CreateClient();
        _admin = await _factory.CreateAccountAsync(admin: true);
        _factory.GitHub.Releases.AddRange([
            ("1.10.0", ["VinaFlash-android-arm64-1.10.0.apk", "VinaFlash-android-universal-1.10.0.apk", "VinaFlash-Setup-x64-1.10.0.exe", "SHA256SUMS.txt"]),
            ("1.9.3", ["VinaFlash-android-arm64-1.9.3.apk", "VinaFlash-Setup-x64-1.9.3.exe", "VinaFlash-macos-universal-1.9.3.dmg"]),
            ("1.9.2", ["VinaFlash-android-arm64-1.9.2.apk"])]);
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task<LatestIn141> LatestAsync() => JsonSerializer.Deserialize<LatestIn141>(await _app.GetStringAsync("/api/app/latest"), Web)!;
    private async Task<LatestAppDto> AskAsync(string platform, string version) => (await _app.GetFromJsonAsync<LatestAppDto>($"/api/app/latest?platform={platform}&version={version}"))!;
    private async Task<ReleaseBoard> BoardAsync() => (await _admin.Client.GetFromJsonAsync<ReleaseBoard>("/api/admin/releases"))!;
    private async Task<ReleaseRow> RowAsync(string version, string platform) => (await BoardAsync()).Releases.Single(r => r.Version == version && r.Platform == platform);

    private async Task SetAsync(string version, string platform, AppReleaseState state, DateTime? at = null)
    {
        var row = await RowAsync(version, platform);
        var response = await _admin.Client.PutAsJsonAsync($"/api/admin/releases/{row.Id}/state", new SaveReleaseState(state, at, Reason, row.UpdatedAtUtc));
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<ProblemDetails>())?.Title;

    [Fact]
    public async Task BeforeAnyoneOpensThePage_TheAnswerIsExactlyWhatItWas()
    {
        string json = await _app.GetStringAsync("/api/app/latest");
        json.Should().Be("""{"version":"1.10.0","downloadUrl":null,"platforms":["android","windows"]}""");
        (await _factory.WithDbAsync(db => db.AppReleases.CountAsync())).Should().Be(0, "app hỏi thì không được tự tạo dữ liệu");

        (await BoardAsync()).Releases.Should().OnlyContain(r => r.State == "announced", "bản đã có trên GitHub coi như đang báo");
        (await _app.GetStringAsync("/api/app/latest")).Should().Be(json, "mở trang quản trị không được làm app thấy khác đi");
    }

    [Fact]
    public async Task OldApps_CanReadEveryAnswer()
    {
        await BoardAsync();
        foreach (string path in new[] { "/api/app/latest", "/api/app/latest?platform=android&version=1.9.2", "/api/app/latest?platform=linux&version=1.0.0" })
        {
            string json = await _app.GetStringAsync(path);
            JsonSerializer.Deserialize<LatestIn141>(json, Web).Should().NotBeNull();
            JsonSerializer.Deserialize<LatestInFirstApps>(json, Web).Should().NotBeNull();
        }
        (await _app.GetStringAsync("/api/app/latest")).Should().NotContain("advice");
    }

    [Fact]
    public async Task HoldingAVersion_FallsBackToTheNextOne_AndTwoPlatformsCanDiffer()
    {
        await BoardAsync();
        await SetAsync("1.10.0", "windows", AppReleaseState.Held);
        (await LatestAsync()).Should().BeEquivalentTo(new LatestIn141("1.10.0", null, ["android"]), "Windows không được báo bản đang giữ");
        (await AskAsync("windows", "1.9.2")).Version.Should().Be("1.9.3");
        (await AskAsync("android", "1.9.2")).Version.Should().Be("1.10.0");

        await SetAsync("1.10.0", "android", AppReleaseState.Held);
        var latest = await LatestAsync();
        latest.Version.Should().Be("1.9.3");
        latest.Platforms.Should().BeEquivalentTo("android", "windows", "macos");
        var site = (await _app.GetFromJsonAsync<SiteController.SiteInfo>("/api/site"))!;
        site.Releases.Should().NotContain(r => r.Version == "1.10.0");
    }

    /// <summary>1.8.0 chỉ phát hành cho Android: máy Windows đang ở 1.7.0 không được báo bản mới.</summary>
    [Fact]
    public async Task AnAndroidOnlyVersion_IsOfferedOnlyToAndroid()
    {
        _factory.GitHub.Releases.Insert(0, ("1.11.0", ["VinaFlash-android-arm64-1.11.0.apk", "VinaFlash-android-universal-1.11.0.apk", "SHA256SUMS.txt"]));
        await BoardAsync();
        (await AskAsync("android", "1.10.0")).Version.Should().Be("1.11.0");
        var windows = await AskAsync("windows", "1.10.0");
        windows.Version.Should().Be("1.10.0");
        windows.Advice!.Level.Should().Be("none");
        (await AskAsync("macos", "1.9.3")).Version.Should().Be("1.9.3");
        (await LatestAsync()).Should().BeEquivalentTo(new LatestIn141("1.11.0", null, ["android"]), "app cũ không gửi tên hệ máy sẽ tự so với danh sách này");
    }

    /// <summary>2.0.0 chỉ phát hành cho Windows: Android, macOS và iOS giữ bản cũ trên trang tải và không bị báo có bản mới.</summary>
    [Fact]
    public async Task AWindowsOnlyVersion_IsOfferedOnlyToWindows()
    {
        _factory.GitHub.Releases.Clear();
        _factory.GitHub.Releases.AddRange([
            ("2.0.0", ["VinaFlash-Setup-x64-2.0.0.exe", "SHA256SUMS.txt"]),
            ("1.9.0", ["VinaFlash-android-arm64-1.9.0.apk", "VinaFlash-android-universal-1.9.0.apk", "VinaFlash-Setup-x64-1.9.0.exe",
                "VinaFlash-macos-universal-1.9.0.dmg", "VinaFlash-ios-unsigned-1.9.0.ipa", "SHA256SUMS.txt"])]);
        await BoardAsync();

        (await AskAsync("windows", "1.9.0")).Version.Should().Be("2.0.0");
        foreach (string platform in new[] { "android", "macos", "ios" })
        {
            (await AskAsync(platform, "1.9.0")).Version.Should().Be("1.9.0", platform);
        }

        (await LatestAsync()).Platforms.Should().BeEquivalentTo(["windows"], "app đời cũ đọc danh sách này để biết bản mới có dành cho mình không");
        var site = (await _app.GetFromJsonAsync<SiteController.SiteInfo>("/api/site"))!;
        site.Releases!.First(r => r.Platform == "windows").Version.Should().Be("2.0.0");
        foreach (string platform in new[] { "android", "macos", "ios" })
        {
            site.Releases!.First(r => r.Platform == platform).Version.Should().Be("1.9.0", platform);
        }
    }

    [Fact]
    public async Task RecallingEverything_MakesTheAppsSilent()
    {
        var first = await RowAsync("1.10.0", "android");
        (await CodeAsync(await _admin.Client.PutAsJsonAsync($"/api/admin/releases/{first.Id}/state", new { state = AppReleaseState.Recalled }))).Should().Be("REASON_REQUIRED");
        foreach (var row in (await BoardAsync()).Releases) await SetAsync(row.Version, row.Platform, AppReleaseState.Recalled);
        var latest = await LatestAsync();
        latest.Version.Should().BeNull();
        latest.Platforms.Should().BeEmpty();
        AppVersion.IsNewer(latest.Version, "1.4.1").Should().BeFalse();
        (await _app.GetFromJsonAsync<SiteController.SiteInfo>("/api/site"))!.Releases.Should().BeEmpty();
        string site = await _app.GetStringAsync("/api/site");
        site.Should().NotContain(Reason, "lý do là chuyện nội bộ");
    }

    [Fact]
    public async Task Schedule_AnnouncesWhenTheTimeComes()
    {
        await BoardAsync();
        var at = _factory.Clock.UtcNow.AddMinutes(10);
        await SetAsync("1.10.0", "android", AppReleaseState.Announced, at);
        await SetAsync("1.10.0", "windows", AppReleaseState.Held);
        (await LatestAsync()).Version.Should().Be("1.9.3");
        (await RowAsync("1.10.0", "android")).State.Should().Be("scheduled");
        _factory.Clock.Offset = TimeSpan.FromMinutes(11);
        (await LatestAsync()).Should().BeEquivalentTo(new LatestIn141("1.10.0", null, ["android"]));
    }

    [Fact]
    public async Task Revert_HoldsTheBadVersion_AndBringsBackTheEarlierOne()
    {
        await BoardAsync();
        await SetAsync("1.9.3", "windows", AppReleaseState.Held);
        var bad = await RowAsync("1.10.0", "windows");
        (await CodeAsync(await _admin.Client.PostAsJsonAsync($"/api/admin/releases/{bad.Id}/revert", new { }))).Should().Be("REASON_REQUIRED");
        (await _admin.Client.PostAsJsonAsync($"/api/admin/releases/{bad.Id}/revert", new { reason = Reason })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await AskAsync("windows", "1.0.0")).Version.Should().Be("1.9.3");
        (await RowAsync("1.10.0", "windows")).State.Should().Be("held");
        (await RowAsync("1.10.0", "android")).State.Should().Be("announced", "hệ máy khác không bị kéo theo");

        var only = await RowAsync("1.9.3", "macos");
        (await CodeAsync(await _admin.Client.PostAsJsonAsync($"/api/admin/releases/{only.Id}/revert", new { reason = Reason }))).Should().Be("NO_EARLIER_VERSION");
    }

    [Fact]
    public async Task NewVersion_IsAnnouncedByItself_UnlessIAskedToApproveFirst()
    {
        await BoardAsync();
        _factory.GitHub.Releases.Insert(0, ("1.11.0", ["a.apk"]));
        (await _admin.Client.PostAsync("/api/admin/releases/sync", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await LatestAsync()).Version.Should().Be("1.11.0");

        (await _admin.Client.PutAsJsonAsync("/api/admin/releases/settings", new ReleaseSettings(false))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        _factory.GitHub.Releases.Insert(0, ("1.12.0", ["a.apk"]));
        (await _admin.Client.PostAsync("/api/admin/releases/sync", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await LatestAsync()).Version.Should().Be("1.11.0");
        (await RowAsync("1.12.0", "android")).State.Should().Be("new");
        (await _admin.Client.GetFromJsonAsync<JsonElement>("/api/admin/todo")).GetProperty("releasesWaiting").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task FilesAddedLaterToAHeldVersion_WaitForMe()
    {
        await BoardAsync();
        await SetAsync("1.10.0", "windows", AppReleaseState.Held);
        _factory.GitHub.Releases[0] = ("1.10.0", [.. _factory.GitHub.Releases[0].Files, "late.dmg"]);
        await _admin.Client.PostAsync("/api/admin/releases/sync", null);
        (await RowAsync("1.10.0", "macos")).State.Should().Be("new");
    }

    [Fact]
    public async Task GitHubDown_KeepsTheOldData_AndSaysSo()
    {
        await BoardAsync();
        _factory.GitHub.IsDown = true;
        var sync = await _admin.Client.PostAsync("/api/admin/releases/sync", null);
        sync.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        (await CodeAsync(sync)).Should().Be("GITHUB_UNAVAILABLE");
        var board = await BoardAsync();
        board.Releases.Should().HaveCount(6).And.OnlyContain(r => r.Files.Count > 0);
        board.Sync.Failed.Should().BeTrue();
        board.Sync.LastSuccessUtc.Should().NotBeNull();
        (await LatestAsync()).Version.Should().Be("1.10.0");

        int calls = _factory.GitHub.Calls;
        await LatestAsync();
        _factory.GitHub.Calls.Should().Be(calls, "vừa lỗi xong thì không hỏi dồn");
        _factory.Clock.Offset = TimeSpan.FromMinutes(11);
        await LatestAsync();
        _factory.GitHub.Calls.Should().Be(calls + 1);
    }

    [Fact]
    public async Task ReleaseRemovedOnGitHub_IsNoLongerOffered_ButStaysInTheTable()
    {
        await BoardAsync();
        _factory.GitHub.Releases.RemoveAt(0);
        (await _admin.Client.PostAsync("/api/admin/releases/sync", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await LatestAsync()).Version.Should().Be("1.9.3");
        var gone = await RowAsync("1.10.0", "android");
        gone.Files.Should().BeEmpty();
        (await CodeAsync(await _admin.Client.PutAsJsonAsync($"/api/admin/releases/{gone.Id}/state", new SaveReleaseState(AppReleaseState.Announced, null, null, null)))).Should().Be("RELEASE_NO_FILES");
    }

    [Fact]
    public async Task MinimumVersion_CanNeverLockPeopleOut()
    {
        await BoardAsync();
        Task<HttpResponseMessage> NudgeAsync(string? minimum, UpdateNudge level) =>
            _admin.Client.PutAsJsonAsync("/api/admin/releases/platforms/android/nudge", new SaveNudge(minimum, level, "Bạn cập nhật nhé", "Please update", null));
        (await CodeAsync(await NudgeAsync("1.10.1", UpdateNudge.Required))).Should().Be("MINIMUM_TOO_HIGH");
        (await CodeAsync(await NudgeAsync(null, UpdateNudge.Required))).Should().Be("INVALID_VERSION");
        (await CodeAsync(await NudgeAsync("abc", UpdateNudge.Gentle))).Should().Be("INVALID_VERSION");
        (await NudgeAsync("1.10.0", UpdateNudge.Required)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await AskAsync("android", "1.9.3")).Advice.Should().BeEquivalentTo(new AppUpdateAdvice("required", "1.10.0", "Bạn cập nhật nhé", "Please update", "Có gì mới ở 1.10.0"));
        (await AskAsync("android", "1.10.0")).Advice!.Level.Should().Be("none");
        (await LatestAsync()).Version.Should().Be("1.10.0");

        await SetAsync("1.10.0", "android", AppReleaseState.Held);
        (await AskAsync("android", "1.9.2")).Advice.Should().Match<AppUpdateAdvice>(a => a.Level == "gentle" && a.MinimumVersion == null, "bản đang giữ thì không được bắt ai cập nhật lên nó");
    }

    [Fact]
    public async Task Support_StartsFromTheRealProject_AndFeedsTheWebsite()
    {
        var site = (await _app.GetFromJsonAsync<SiteController.SiteInfo>("/api/site"))!;
        site.Releases.Should().BeNull("chưa lấy lần nào thì trang web tự đọc GitHub");
        site.Platforms.Select(p => (p.Platform, p.MinOs)).Should().Equal(("android", "5.0"), ("windows", "10"), ("macos", "12"), ("ios", "15"), ("linux", null));

        await BoardAsync();
        (await _admin.Client.PutAsJsonAsync("/api/admin/releases/platforms/windows/support", new SaveSupport("10", "11", new DateOnly(2027, 10, 1), "Nên lên Windows 11", "Move to Windows 11", false, null))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        site = (await _app.GetFromJsonAsync<SiteController.SiteInfo>("/api/site"))!;
        site.Platforms.Single(p => p.Platform == "windows").Should().Be(new PublicSupport("windows", "released", "10", "11", new DateOnly(2027, 10, 1), "Nên lên Windows 11", "Move to Windows 11"));
        site.Platforms.Single(p => p.Platform == "linux").Stage.Should().Be("none");
    }

    [Fact]
    public async Task StoreButton_OnlyAppearsWhenISayItIsOpen()
    {
        Task<HttpResponseMessage> SaveAsync(StoreListingState state, string? link) =>
            _admin.Client.PostAsJsonAsync("/api/admin/releases/stores", new SaveStore("Microsoft Store", "windows", "1.4.1", new DateOnly(2026, 12, 20), state, link, "Ghi chú riêng", null));
        (await CodeAsync(await SaveAsync(StoreListingState.Open, null))).Should().Be("LINK_REQUIRED");
        (await CodeAsync(await SaveAsync(StoreListingState.Open, "http://apps.microsoft.com/x"))).Should().Be("INVALID_LINK");
        (await CodeAsync(await SaveAsync(StoreListingState.Open, "javascript:alert(1)"))).Should().Be("INVALID_LINK");
        (await SaveAsync(StoreListingState.InReview, "https://apps.microsoft.com/detail/x")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _app.GetFromJsonAsync<SiteController.SiteInfo>("/api/site"))!.Stores.Should().BeEmpty();
        (await SaveAsync(StoreListingState.Open, "https://apps.microsoft.com/detail/x")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        string json = await _app.GetStringAsync("/api/site");
        json.Should().Contain("https://apps.microsoft.com/detail/x").And.NotContain("Ghi chú riêng");
    }

    [Fact]
    public async Task TwoAdmins_TheSecondIsToldInsteadOfOverwriting()
    {
        var seen = await RowAsync("1.9.2", "android");
        await SetAsync("1.9.2", "android", AppReleaseState.Held);
        var late = await _admin.Client.PutAsJsonAsync($"/api/admin/releases/{seen.Id}/state", new SaveReleaseState(AppReleaseState.Recalled, null, Reason, seen.UpdatedAtUtc));
        late.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CodeAsync(late)).Should().Be("DATA_CHANGED");
    }
}
