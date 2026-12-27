using System.Text.Json;
using FluentAssertions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Notifications;
using VinaFlash.Infrastructure.Local.Services;

namespace VinaFlash.Tests.Unit;

/// <summary>Phần logic dùng chung cho Android, Windows, macOS, iOS và Linux.</summary>
public class CrossPlatformTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    // Bản 1.3.0 đang nằm trên máy người dùng chỉ biết hai trường này
    private sealed record OldLatestAppDto(string? Version, string? DownloadUrl);

    [Theory]
    [InlineData("VinaFlash-android-arm64-1.4.0.apk", AppPlatform.Android)]
    [InlineData("VinaFlash-Setup-x64-1.4.0.exe", AppPlatform.Windows)]
    [InlineData("VinaFlash-macos-universal-1.4.0.dmg", AppPlatform.MacOS)]
    [InlineData("VinaFlash-ios-unsigned-1.4.0.ipa", AppPlatform.IOS)]
    [InlineData("VinaFlash-linux-x64-1.4.0.AppImage", AppPlatform.Linux)]
    [InlineData("SHA256SUMS.txt", null)]
    [InlineData(null, null)]
    public void InstallerFile_BelongsToOnePlatform(string? file, string? platform) => AppPlatform.OfFile(file).Should().Be(platform);

    [Fact]
    public void NewVersion_IsAnnouncedOnlyWhereThereIsAFile()
    {
        var release = new LatestAppDto("1.4.0", "https://example.test/download", AppPlatform.OfFiles(["a.apk", "b.apk", "c.exe", "SHA256SUMS.txt"]));
        release.Platforms.Should().Equal(AppPlatform.Android, AppPlatform.Windows);
        AppPlatform.HasFileFor(release, AppPlatform.Windows).Should().BeTrue();
        AppPlatform.HasFileFor(release, AppPlatform.MacOS).Should().BeFalse();
    }

    [Fact]
    public void OldServer_StillAnnouncesToAndroidAndWindowsOnly()
    {
        var answer = JsonSerializer.Deserialize<LatestAppDto>("""{"version":"1.4.0","downloadUrl":"https://example.test/download"}""", Web)!;
        answer.Platforms.Should().BeNull();
        AppPlatform.HasFileFor(answer, AppPlatform.Android).Should().BeTrue();
        AppPlatform.HasFileFor(answer, AppPlatform.Windows).Should().BeTrue();
        AppPlatform.HasFileFor(answer, AppPlatform.IOS).Should().BeFalse();
    }

    [Fact]
    public void OldApp_StillReadsTheNewAnswer()
    {
        string answer = JsonSerializer.Serialize(new LatestAppDto("1.4.0", "https://example.test/download", [AppPlatform.MacOS]), Web);
        JsonSerializer.Deserialize<OldLatestAppDto>(answer, Web).Should().Be(new OldLatestAppDto("1.4.0", "https://example.test/download"));
    }

    [Theory]
    [InlineData("vinaflash://invite?code=AB12", "friends?code=AB12")]
    [InlineData("vinaflash://invite?code=a%26b", "friends?code=a%26b")]
    [InlineData("vinaflash://payment?order=0f8fad5b-d9cb-469f-a165-70867728950e", "payment?order=0f8fad5bd9cb469fa16570867728950e")]
    [InlineData("vinaflash://payment?order=khong-phai-ma", null)]
    [InlineData("vinaflash://invite", null)]
    [InlineData("vinaflash://settings", null)]
    [InlineData("https://invite?code=AB12", null)]
    [InlineData("rác", null)]
    [InlineData(null, null)]
    public void Link_OpensOnlyKnownScreens(string? url, string? route) => AppLink.RouteOf(url).Should().Be(route);

    [Fact]
    public void DailyReminder_IsBookedAheadOncePerDay()
    {
        var evening = new DateTimeOffset(2026, 12, 24, 18, 0, 0, TimeSpan.FromHours(7));
        var ahead = ReminderSchedule.DailyAhead(evening, new TimeOnly(20, 0), studiedToday: false, days: 14);
        ahead.Should().HaveCount(14).And.OnlyHaveUniqueItems().And.BeInAscendingOrder();
        ahead[0].Should().Be(evening.AddHours(2));
        ReminderSchedule.DailyAhead(evening, new TimeOnly(20, 0), studiedToday: true, days: 14)[0].Should().Be(evening.AddHours(26));
    }

    [Theory]
    [InlineData(LessonKey.One, LessonAction.Pick, 0)]
    [InlineData(LessonKey.Three, LessonAction.Pick, 2)]
    [InlineData(LessonKey.Four, LessonAction.None, 0)] // chỉ có ba đáp án
    [InlineData(LessonKey.Space, LessonAction.Replay, 0)]
    [InlineData(LessonKey.Escape, LessonAction.Leave, 0)]
    [InlineData(LessonKey.Enter, LessonAction.None, 0)] // chưa chọn thì chưa kiểm tra được
    public void LessonKeys_OnAFreshChoice(LessonKey key, LessonAction action, int choice) =>
        LessonKeys.Resolve(key, new LessonMoment(false, false, false, false, true, 3)).Should().Be((action, choice));

    [Fact]
    public void LessonKeys_FollowTheLesson()
    {
        var ready = new LessonMoment(false, false, false, CanCheck: true, true, 4);
        LessonKeys.Resolve(LessonKey.Enter, ready).Action.Should().Be(LessonAction.Check);
        LessonKeys.Resolve(LessonKey.Enter, ready with { IsChecked = true }).Action.Should().Be(LessonAction.Next);
        LessonKeys.Resolve(LessonKey.One, ready with { IsChecked = true }).Action.Should().Be(LessonAction.None);

        // Đang gõ câu trả lời: số và dấu cách là chữ, còn Enter vẫn kiểm tra
        var typing = ready with { Typing = true };
        LessonKeys.Resolve(LessonKey.Two, typing).Action.Should().Be(LessonAction.None);
        LessonKeys.Resolve(LessonKey.Space, typing).Action.Should().Be(LessonAction.None);
        LessonKeys.Resolve(LessonKey.Enter, typing).Action.Should().Be(LessonAction.Check);

        // Màn kết quả: đi tiếp được, không hỏi thoát nữa
        var finished = ready with { IsFinished = true };
        LessonKeys.Resolve(LessonKey.Enter, finished).Action.Should().Be(LessonAction.Next);
        LessonKeys.Resolve(LessonKey.Escape, finished).Action.Should().Be(LessonAction.None);
    }

    [Fact]
    public void SessionFile_KeepsSecretsUnreadable()
    {
        string folder = Directory.CreateTempSubdirectory("vf-session").FullName;
        try
        {
            var store = new EncryptedFileStore(folder);
            store.Get("access").Should().BeNull();
            store.Set("access", "gia-tri-thu-nghiem");
            store.Set("refresh", "gia-tri-thu-hai");

            new EncryptedFileStore(folder).Get("access").Should().Be("gia-tri-thu-nghiem");
            foreach (string file in Directory.GetFiles(folder))
            {
                System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(file)).Should().NotContain("gia-tri");
                if (!OperatingSystem.IsWindows()) File.GetUnixFileMode(file).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            store.Remove("access");
            store.Get("access").Should().BeNull();
            store.Get("refresh").Should().Be("gia-tri-thu-hai");
            store.Remove("refresh");
            Directory.GetFiles(folder).Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void SessionFile_DamagedMeansSignedOut()
    {
        string folder = Directory.CreateTempSubdirectory("vf-session").FullName;
        try
        {
            var store = new EncryptedFileStore(folder);
            store.Set("access", "gia-tri-thu-nghiem");
            string data = Directory.GetFiles(folder).Single(f => f.EndsWith("session.bin", StringComparison.Ordinal));
            byte[] bytes = File.ReadAllBytes(data);
            bytes[^1] ^= 1;
            File.WriteAllBytes(data, bytes);

            store.Get("access").Should().BeNull();
            store.Set("access", "gia-tri-moi");
            store.Get("access").Should().Be("gia-tri-moi");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
