using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using FluentAssertions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Updates;
using VinaFlash.Infrastructure.Local.Updates;

namespace VinaFlash.Tests.Unit;

public sealed class AppUpdateTests
{
    private const string Release = "https://github.com/datweb07/VinaFlash/releases/download/v1.10.0/";
    private static readonly string Sha = new('a', 64);
    private static readonly DateTime Now = new(2026, 12, 28, 8, 0, 0, DateTimeKind.Utc);

    private static LatestAppDto Latest(string? level, string version = "1.10.0", IReadOnlyList<AppFileDto>? files = null, IReadOnlyList<AppStoreDto>? stores = null) =>
        new(version, "https://example.test/download", [AppPlatform.Android, AppPlatform.Windows], level is null ? null : new AppUpdateAdvice(level), files, stores);

    [Theory]
    [InlineData("gentle", true, UpdateLevel.Gentle)]
    [InlineData(null, true, UpdateLevel.Gentle)]
    [InlineData("mức-lạ", true, UpdateLevel.Gentle)]
    [InlineData("recommended", true, UpdateLevel.Recommended)]
    [InlineData("required", true, UpdateLevel.Required)]
    [InlineData("required", false, UpdateLevel.Recommended)] // chỉ còn câu trả lời cũ: không được khóa
    [InlineData("none", true, UpdateLevel.None)]
    public void Level_FollowsTheServer_ButOldAnswersNeverLock(string? level, bool fresh, UpdateLevel expected) =>
        UpdatePolicy.LevelOf(Latest(level), "1.9.3", AppPlatform.Android, fresh).Should().Be(expected);

    [Theory]
    [InlineData("1.10.0")]
    [InlineData("1.11.0")]
    [InlineData("không đọc được")]
    public void NothingNewer_NothingToSay(string current) =>
        UpdatePolicy.LevelOf(Latest("required"), current, AppPlatform.Android, true).Should().Be(UpdateLevel.None);

    [Fact]
    public void Gentle_ComesBackEveryThreeDays_ThreeTimes()
    {
        var memory = new UpdateMemory();
        var asked = new List<int>();
        for (int day = 0; day < 40; day++)
        {
            var now = Now.AddDays(day);
            if (!UpdatePolicy.ShouldAsk(UpdateLevel.Gentle, memory, "1.10.0", now)) continue;
            asked.Add(day);
            memory = memory.Asked("1.10.0", now);
        }

        asked.Should().Equal(0, 3, 6);
        UpdatePolicy.ShouldAsk(UpdateLevel.Gentle, memory, "1.11.0", Now.AddDays(7)).Should().BeTrue("bản khác thì đếm lại từ đầu");
        UpdatePolicy.HasUpdate(Latest("gentle"), "1.9.3", AppPlatform.Android).Should().BeTrue("chấm ở Cài đặt vẫn còn");
    }

    [Fact]
    public void Recommended_IsOnceADay_AndRequiredIsEveryTime()
    {
        var memory = new UpdateMemory().Asked("1.10.0", Now);
        UpdatePolicy.ShouldAsk(UpdateLevel.Recommended, memory, "1.10.0", Now.AddHours(23)).Should().BeFalse();
        UpdatePolicy.ShouldAsk(UpdateLevel.Recommended, memory, "1.10.0", Now.AddHours(24)).Should().BeTrue();
        UpdatePolicy.ShouldAsk(UpdateLevel.Recommended, memory, "1.10.0", Now.AddDays(-5)).Should().BeFalse("đồng hồ bị lùi");
        UpdatePolicy.ShouldAsk(UpdateLevel.Required, memory, "1.10.0", Now).Should().BeTrue();
    }

    [Fact]
    public void File_MatchesTheChip_AndNeedsAChecksum()
    {
        AppFileDto arm = new(AppFileKind.AndroidArm64, Release + "a.apk", 10, Sha), all = new(AppFileKind.AndroidUniversal, Release + "u.apk", 20, Sha);
        var answer = Latest("gentle", files: [arm, all]);
        UpdatePolicy.PickFile(answer, AppPlatform.Android, isArm64: true).Should().Be(arm);
        UpdatePolicy.PickFile(answer, AppPlatform.Android, isArm64: false).Should().Be(all);
        UpdatePolicy.PickFile(answer, AppPlatform.Windows, isArm64: false).Should().BeNull();
        UpdatePolicy.PickFile(Latest("gentle", files: [arm with { Sha256 = null }]), AppPlatform.Android, true).Should().BeNull();
        UpdatePolicy.PickFile(Latest("gentle"), AppPlatform.Android, true).Should().BeNull("máy chủ cũ chưa gửi danh sách tệp");
    }

    [Theory]
    [InlineData(Release + "a.apk", false, true)]
    [InlineData("http://github.com/datweb07/VinaFlash/releases/download/v1/a.apk", false, false)]
    [InlineData("https://github.com/ai-do/VinaFlash/releases/download/v1/a.apk", false, false)]
    [InlineData("https://github.com.example.test/datweb07/VinaFlash/releases/download/v1/a.apk", false, false)]
    [InlineData("https://github.com@example.test/datweb07/VinaFlash/releases/download/v1/a.apk", false, false)]
    [InlineData("https://github.com/datweb07/VinaFlash/releases/download/../../../x/y.apk", false, false)]
    [InlineData("http://localhost:8080/a.apk", false, false)]
    [InlineData("http://localhost:8080/a.apk", true, true)]
    [InlineData(null, true, false)]
    public void OnlyOurOwnReleases_AreTrusted(string? url, bool dev, bool trusted) => UpdatePolicy.IsTrusted(url, dev).Should().Be(trusted);

    [Fact]
    public void Store_IsOpenedOnlyWhenItAlreadyHasThisVersion()
    {
        var answer = Latest("gentle", stores: [new("APKPure", "https://apkpure.com/vinaflash", "1.9.3"), new("Uptodown", "https://vinaflash.vn.uptodown.com/android", "1.10.0")]);
        UpdatePolicy.StoreLink(answer, "com.uptodown").Should().Be("https://vinaflash.vn.uptodown.com/android");
        UpdatePolicy.StoreLink(answer, "com.apkpure.aegon").Should().BeNull("cửa hàng còn ở bản cũ");
        UpdatePolicy.StoreLink(answer, "com.android.chrome").Should().BeNull();
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData(null, false, false)]
    [InlineData("1.4.1", true, true)]
    [InlineData("1.5.0", true, false)]
    public void WhatsNew_IsForPeopleWhoHadAnOlderVersion(string? last, bool used, bool shown) =>
        UpdatePolicy.JustUpdated(last, "1.5.0", used).Should().Be(shown);

    [Fact]
    public void Notes_BecomeAFewPlainLines()
    {
        var lines = UpdateNotes.Lines("## Có gì mới\r\n\r\n- **Dạy Nghé** mỗi ngày\r\n- Xem [hướng dẫn](https://x.test/a)\r\n* <b>Truyện</b> mới https://x.test\r\n- Bốn\r\n- Năm");
        lines.Should().Equal("Dạy Nghé mỗi ngày", "Xem hướng dẫn", "Truyện mới", "Bốn");
        UpdateNotes.Lines("# Tiêu đề\nMột đoạn văn.").Should().Equal("Một đoạn văn.");
        UpdateNotes.Lines(null).Should().BeEmpty();
        UpdateNotes.Lines("- " + string.Concat(Enumerable.Repeat("dài ", 90)))[0].Length.Should().BeLessThan(150);
    }

    /// <summary>Bản Windows từng không bao giờ hiện "Có gì mới" vì so "1.6.0.0" với "1.6.0".</summary>
    [Theory]
    [InlineData("1.6.0.0", "1.6.0")]
    [InlineData("1.6.0.1", "1.6.0")]
    [InlineData("1.6.0", "1.6.0")]
    [InlineData("lạ", "lạ")]
    public void ShortVersion_IsTheSameOnEveryPlatform(string raw, string shown) => AppVersion.Short(raw).Should().Be(shown);

    [Theory]
    [InlineData("VinaFlash-android-arm64-1.5.0.apk", AppFileKind.AndroidArm64)]
    [InlineData("VinaFlash-android-universal-1.5.0.apk", AppFileKind.AndroidUniversal)]
    [InlineData("VinaFlash-Setup-x64-1.5.0.exe", AppFileKind.WindowsSetup)]
    [InlineData("VinaFlash-macos-universal-1.5.0.dmg", null)]
    [InlineData("SHA256SUMS.txt", null)]
    public void FileKind_IsReadFromItsName(string name, string? kind) => AppFileKind.Of(name).Should().Be(kind);

    // ----- Tải tệp -----

    /// <summary>Máy chủ giả: có thể ngắt giữa chừng và có hoặc không hỗ trợ tải tiếp.</summary>
    private sealed class FileServer(byte[] body) : HttpMessageHandler
    {
        public int? CutAfter { get; set; }
        public bool Resumes { get; set; } = true;
        public List<long> Starts { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            long from = Resumes ? request.Headers.Range?.Ranges.Single().From ?? 0 : 0;
            Starts.Add(from);
            byte[] rest = body[(int)from..];
            if (CutAfter is { } cut) rest = rest[..Math.Min(cut, rest.Length)];
            var response = new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK) { Content = new ByteArrayContent(rest) };
            if (from > 0) response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, body.Length - 1, body.Length);
            return Task.FromResult(response);
        }
    }

    private static async Task WithFolderAsync(Func<string, Task> work)
    {
        string folder = Directory.CreateTempSubdirectory("vf-update").FullName;
        try
        {
            await work(folder);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static readonly byte[] Body = Enumerable.Range(0, 300_000).Select(i => (byte)(i * 7)).ToArray();
    private static AppFileDto FileOf(byte[] body) => new(AppFileKind.AndroidArm64, Release + "a.apk", body.Length, Convert.ToHexString(SHA256.HashData(body)).ToLowerInvariant());

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task DroppedConnection_ContinuesNextTime(bool serverResumes) => WithFolderAsync(async folder =>
    {
        var server = new FileServer(Body) { CutAfter = 100_000, Resumes = serverResumes };
        var downloader = new UpdateDownloader(new HttpClient(server), folder);
        (await downloader.FetchAsync(FileOf(Body), ".apk", null, default)).Outcome.Should().Be(DownloadOutcome.NoNetwork);

        server.CutAfter = null;
        var (outcome, path) = await downloader.FetchAsync(FileOf(Body), ".apk", null, default);
        outcome.Should().Be(DownloadOutcome.Ready);
        (await File.ReadAllBytesAsync(path!)).Should().Equal(Body);
        server.Starts.Should().Equal(0, serverResumes ? 100_000 : 0);

        await downloader.FetchAsync(FileOf(Body), ".apk", null, default);
        server.Starts.Should().HaveCount(2, "tệp đã kiểm xong thì không tải lại");
    });

    [Fact]
    public Task WrongFile_IsDeleted() => WithFolderAsync(async folder =>
    {
        var other = (byte[])Body.Clone();
        other[5]++;
        var downloader = new UpdateDownloader(new HttpClient(new FileServer(other)), folder);
        (await downloader.FetchAsync(FileOf(Body), ".apk", null, default)).Should().Be((DownloadOutcome.Damaged, null));
        Directory.GetFiles(folder).Should().BeEmpty();
    });

    [Fact]
    public Task FullDisk_AndCancel_AreToldApart() => WithFolderAsync(async folder =>
    {
        var server = new FileServer(Body);
        (await new UpdateDownloader(new HttpClient(server), folder, _ => 1000).FetchAsync(FileOf(Body), ".apk", null, default)).Outcome.Should().Be(DownloadOutcome.NoSpace);
        server.Starts.Should().BeEmpty("không đủ chỗ thì chưa tải");
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();
        (await new UpdateDownloader(new HttpClient(server), folder).FetchAsync(FileOf(Body), ".apk", null, stop.Token)).Outcome.Should().Be(DownloadOutcome.Cancelled);
    });

    /// <summary>Như Android khi mạng treo: đọc mãi không xong và không nghe lệnh hủy.</summary>
    private sealed class HangingStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => new(new TaskCompletionSource<int>().Task);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) => new TaskCompletionSource<int>().Task;
    }

    private sealed class HangingServer : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new HangingStream()) });
    }

    [Fact]
    public Task HangingNetwork_StopsWhenAsked_AndByItself() => WithFolderAsync(async folder =>
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var asked = new UpdateDownloader(new HttpClient(new HangingServer()), folder).FetchAsync(FileOf(Body), ".apk", null, stop.Token);
        (await asked.WaitAsync(TimeSpan.FromSeconds(10))).Outcome.Should().Be(DownloadOutcome.Cancelled);

        var alone = new UpdateDownloader(new HttpClient(new HangingServer()), folder, stallLimit: TimeSpan.FromMilliseconds(100)).FetchAsync(FileOf(Body), ".apk", null, default);
        (await alone.WaitAsync(TimeSpan.FromSeconds(10))).Outcome.Should().Be(DownloadOutcome.NoNetwork);
    });

    [Fact]
    public Task FinishedFile_ThatWasTamperedWith_IsFetchedAgain() => WithFolderAsync(async folder =>
    {
        var server = new FileServer(Body);
        var downloader = new UpdateDownloader(new HttpClient(server), folder);
        var (_, path) = await downloader.FetchAsync(FileOf(Body), ".apk", null, default);
        await File.WriteAllTextAsync(path!, "tệp khác");
        (await downloader.FetchAsync(FileOf(Body), ".apk", null, default)).Outcome.Should().Be(DownloadOutcome.Ready);
        (await File.ReadAllBytesAsync(path!)).Should().Equal(Body);
    });
}
