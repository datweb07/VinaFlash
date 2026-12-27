using System.Text.Json;
using System.Text.RegularExpressions;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Services;

namespace VinaFlash.Tests;

/// <summary>Giữ các quy tắc giao diện: một hình một nghĩa, một kiểu chữ trên nút, vùng chạm nào cũng có phản hồi.</summary>
public sealed class PolishGuardTests
{
    private static string Mobile => Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Mobile");

    private static IEnumerable<(string File, string Text)> Sources() =>
        new[] { "Views", "Components", "ViewModels", "Services" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(Mobile, folder), "*.*", SearchOption.AllDirectories))
            .Where(path => path.EndsWith(".cs") || path.EndsWith(".xaml"))
            .Select(path => (Path.GetRelativePath(Mobile, path).Replace('\\', '/'), File.ReadAllText(path)))
            .Where(source => !source.Item1.StartsWith("Views/DevTools/"));

    // ----- Biểu tượng -----

    private static List<(string Name, string Image)> Icons() =>
        Regex.Matches(File.ReadAllText(Path.Combine(Mobile, "Components", "VfIcons.cs")), @"const string (\w+) = ""([\w.]+)""")
            .Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList();

    [Fact]
    public void EveryIcon_HasOneMeaning_AndExists()
    {
        var icons = Icons();
        Assert.True(icons.Count > 40);
        var shared = icons.GroupBy(i => i.Image).Where(g => g.Count() > 1).Select(g => $"{g.Key}: {string.Join(", ", g.Select(i => i.Name))}");
        Assert.Empty(shared);
        var images = Directory.EnumerateFiles(Path.Combine(Mobile, "Resources", "Images")).Select(Path.GetFileNameWithoutExtension).ToHashSet();
        Assert.Empty(icons.Where(i => !images.Contains(Path.GetFileNameWithoutExtension(i.Image))).Select(i => i.Image));
    }

    [Fact]
    public void Icons_AreNamed_NotTypedAsFiles()
    {
        // Hình trong từ điển phải gọi bằng tên, để không ai mượn nó cho nghĩa khác
        var images = Icons().Select(i => i.Image).ToHashSet();
        var typed = Sources().Where(s => s.File != "Components/VfIcons.cs")
            .SelectMany(s => Regex.Matches(s.Text, @"""(\w+\.png)""").Where(m => images.Contains(m.Groups[1].Value)).Select(m => $"{s.File}: {m.Groups[1].Value}"));
        Assert.Empty(typed);
    }

    // ----- Chạm -----

    private static readonly (string File, int Count, string Reason)[] BareTaps =
    [
        ("Components/FlashyView.cs", 1, "Flashy tự nhảy khi bị chạm"),
        ("Components/Lesson/FillBlankView.cs", 1, "từ trong chỗ trống còn phải kéo thả; chạm thì bay về, có tiếng và rung"),
        ("Components/Lesson/WordTile.cs", 1, "thẻ từ còn phải kéo thả; chạm thì bay, có tiếng và rung"),
        ("Components/Overlays/VfOverlayPage.cs", 1, "chạm nền tối để đóng"),
        ("Components/Rewards/LessonResultView.cs", 1, "chạm bất kỳ đâu để tua nhanh"),
        ("Components/Rewards/RewardCeremonyPage.cs", 1, "chạm bất kỳ đâu để tua nhanh"),
        ("Components/VfToggleSwitch.xaml", 1, "nút gạt tự trượt, có tiếng và rung"),
        ("Views/PracticeCenterPage.xaml", 1, "chạm nền tối để đóng bảng lọc"),
        ("Views/StudyPage.xaml", 2, "thẻ học lật và kéo; có tiếng lật")
    ];

    [Fact]
    public void BareTaps_AreOnlyTheKnownOnes()
    {
        var found = Sources().Select(s => (s.File, Count: Regex.Matches(s.Text, @"<TapGestureRecognizer|new TapGestureRecognizer|new\(\)\s*\{\s*Tapped").Count))
            .Where(s => s.Count > 0).OrderBy(s => s.File, StringComparer.Ordinal).ToList();
        Assert.Equal(BareTaps.Select(b => (b.File, b.Count)).OrderBy(b => b.File, StringComparer.Ordinal), found);
    }

    [Fact]
    public void EverySwitch_HasANameForScreenReaders()
    {
        var unnamed = Sources().Where(s => !s.File.Contains("DevTools"))
            .SelectMany(s => Regex.Matches(s.Text, @"<components:VfToggleSwitch\b[^>]*>|new VfToggleSwitch\b[^;]*;")
                .Where(m => !m.Value.Contains("Label")).Select(m => $"{s.File}: {m.Value}"));
        Assert.Empty(unnamed);
    }

    [Fact]
    public void TappableCards_HoldNoOtherButton()
    {
        // Thẻ có TapCommand được phủ một nút trong suốt, nút nằm bên trong sẽ không bao giờ bấm được
        var blocked = Sources().Where(s => s.File.EndsWith(".xaml"))
            .SelectMany(s => Regex.Matches(s.Text, @"<components:SurfaceCard\b[^>]*\bTapCommand=.*?</components:SurfaceCard>", RegexOptions.Singleline)
                .Where(m => Regex.IsMatch(m.Value, @"<(components:\w*Button|Button|ImageButton|Switch|components:VfToggleSwitch|Entry|Editor)\b"))
                .Select(_ => s.File));
        Assert.Empty(blocked);
    }

    // ----- Câu hỏi -----

    [Theory]
    [InlineData("breakfast ", true)]
    [InlineData("Lunch", false)]
    [InlineData(null, false)]
    public void ChoiceAudio_ThatIsTheAnswer_IsHeldBack(string? audio, bool reveals) =>
        Assert.Equal(reveals, new VinaFlash.Application.Exercises.MultipleChoicePayload(["Breakfast", "Lunch"], 0, AudioText: audio).AudioRevealsAnswer());

    [Fact]
    public void WordOrder_BankHasEveryWord_IncludingRepeatsAndDistractors()
    {
        var bank = new VinaFlash.Application.Exercises.WordOrderPayload("Tôi rất rất vui", ["I", "am", "very", "very", "happy"], ["sad"]).ShuffledTokens();
        Assert.Equal(["I", "am", "happy", "sad", "very", "very"], bank.Order(StringComparer.Ordinal));
    }

    // ----- Flashy -----

    [Fact]
    public void EveryFlashyMood_HasItsOwnClip()
    {
        // Thiếu đoạn thì app không báo lỗi, Flashy chỉ đứng im
        string view = File.ReadAllText(Path.Combine(Mobile, "Components", "FlashyView.cs"));
        var moods = Regex.Match(view, @"enum FlashyMood \{([^}]*)\}").Groups[1].Value.Split(',', StringSplitOptions.TrimEntries).Select(m => m.ToLowerInvariant()).ToList();
        string clips = string.Concat(Directory.EnumerateFiles(Path.Combine(Mobile, "Resources", "Raw", "anim"), "flashy*.json").Select(File.ReadAllText));
        var names = Regex.Matches(clips, @"""cm"":""(\w+)""").Select(m => m.Groups[1].Value.Replace("idle_", "")).ToList();
        Assert.True(moods.Count >= 14);
        Assert.Empty(moods.Except(names));
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    // ----- Màu -----

    [Fact]
    public void ColorNames_InCode_AllExist()
    {
        // Gõ sai tên màu vẫn compile được nhưng app sập khi vẽ
        string colors = string.Concat(Directory.EnumerateFiles(Path.Combine(Mobile, "Resources", "Styles"), "*.xaml").Select(File.ReadAllText));
        var known = Regex.Matches(colors, @"x:Key=""(\w+)""").Select(m => m.Groups[1].Value).ToHashSet();
        var missing = Sources().SelectMany(s =>
            Regex.Matches(s.Text, @"(?:ThemeTokenHelper\.)?\bThemed\(([^()]*)\)").SelectMany(m => Names(m).SelectMany(n => new[] { n + "Light", n + "Dark" }))
                .Concat(Regex.Matches(s.Text, @"ThemeTokenHelper\.Get\(([^()]*)\)").SelectMany(Names))
                .Where(name => !known.Contains(name)).Select(name => $"{s.File}: {name}"));
        Assert.Empty(missing.Distinct());

        static IEnumerable<string> Names(Match call) => call.Groups[1].Value.IndexOfAny(['$', '+']) >= 0 ? [] : Regex.Matches(call.Groups[1].Value, @"(?<!==\s*|is\s+|or\s+)""(\w+)""").Select(n => n.Groups[1].Value);
    }

    // ----- Chữ -----

    [Theory]
    [InlineData("KIỂM TRA", "Kiểm tra")]
    [InlineData("kiểm tra", "Kiểm tra")]
    [InlineData("ÔN +20 XP", "Ôn +20 XP")]
    [InlineData("+20 XP", "+20 XP")]
    [InlineData("50 xu", "50 xu")]
    [InlineData("IELTS", "IELTS")]
    [InlineData("TOEIC", "TOEIC")]
    [InlineData("", "")]
    public void Buttons_ShareOneCasing(string typed, string shown) => Assert.Equal(shown, ButtonCase.Apply(typed));

    [Theory]
    [InlineData(0, "0")]
    [InlineData(9999, "9999")]
    [InlineData(10000, "10K")]
    [InlineData(12599, "12,5K")]
    [InlineData(100129, "100K")]
    [InlineData(999999, "999K")]
    [InlineData(1250000, "1,2M")]
    public void HeaderNumbers_StayShort_AndNeverRoundUp(long value, string shown) => Assert.Equal(shown, CompactNumber.Format(value));

    [Fact]
    public void Strings_AreNotShouted()
    {
        string resx = File.ReadAllText(Path.Combine(Mobile, "Resources", "Strings", "AppStrings.resx"));
        var shouted = Regex.Matches(resx, @"<data name=""(\w+)""[^>]*><value>(.*?)</value>", RegexOptions.Singleline)
            .Where(m => m.Groups[2].Value.Count(char.IsLetter) > 4 && m.Groups[2].Value.Where(char.IsLetter).All(char.IsUpper))
            .Select(m => m.Groups[1].Value).Where(name => name != "ThuTuChuHai");
        Assert.Empty(shouted);
    }

    [Fact]
    public void Praise_And_Comfort_HaveEnoughLines_AndNeverRepeatBackToBack()
    {
        string resx = File.ReadAllText(Path.Combine(Mobile, "Resources", "Strings", "AppStrings.resx"));
        foreach (string name in new[] { "LoiKhen", "LoiDongVien" })
        {
            string joined = Regex.Match(resx, $@"<data name=""{name}""[^>]*><value>(.*?)</value>").Groups[1].Value;
            var lines = joined.Split('|');
            Assert.True(lines.Distinct().Count() >= 8, name);
            var wheel = PhraseWheel.Parse(joined);
            var heard = Enumerable.Range(0, lines.Length * 20).Select(_ => wheel.Next()).ToList();
            Assert.DoesNotContain(heard.Zip(heard.Skip(1)), pair => pair.First == pair.Second);
            Assert.Equal(lines.Length, heard.Take(lines.Length).Distinct().Count());
        }
    }

    // ----- Ảnh đại diện -----

    private static string Seeder() => File.ReadAllText(Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Infrastructure.Server", "Persistence", "Seed", "AvatarSeeder.cs"));

    [Fact]
    public void EverySeededPart_ChangesTheDrawing()
    {
        var plain = AvatarDefaults.For("nền");
        var codes = Regex.Matches(Seeder(), @"(?<!AssetKey = )""((?:bg|body|face|hair|hat|acc|frame)_[a-z0-9_]+)""").Select(m => m.Groups[1].Value).Distinct().Where(c => !c.EndsWith("_none")).ToList();
        Assert.True(codes.Count > 60);
        foreach (string code in codes)
        {
            // So với bản không mặc gì ở lớp đó: mã lạ sẽ vẽ ra hình trống
            var worn = AvatarArt.Compose(AvatarOutfit.Wear(plain, code)).ToList();
            var unknown = AvatarArt.Compose(AvatarOutfit.Wear(plain, code.Split('_')[0] + "_none")).ToList();
            Assert.NotEmpty(worn);
            if (code.Split('_')[0] is "hat" or "acc" or "frame") Assert.False(worn.SequenceEqual(unknown), code);
        }
    }

    [Fact]
    public void DefaultFace_IsStable_Free_AndVaried()
    {
        string seeder = Seeder();
        var people = Enumerable.Range(1, 200).Select(i => new Guid(i, 0, 0, new byte[8])).ToList();
        var faces = people.Select(AvatarDefaults.For).ToList();
        Assert.Equal(faces, people.Select(AvatarDefaults.For));
        Assert.True(faces.Distinct().Count() > 60, $"chỉ có {faces.Distinct().Count()} gương mặt");
        foreach (string code in faces.SelectMany(f => new[] { f.BackgroundCode, f.BodyCode, f.FaceCode, f.HairCode }).Distinct())
        {
            Assert.Contains($"\"{code}\"", seeder);
        }
    }

    // ----- Lộ trình -----

    [Fact]
    public void Lessons_GetTheirOwnPicture()
    {
        string seed = Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Infrastructure.Server", "Persistence", "Seed", "course-48-vi.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(seed));
        var titles = Titles(doc.RootElement).Distinct().ToList();
        Assert.True(titles.Count > 20, $"đọc được {titles.Count} bài");
        var missing = titles.Where(t => LessonTopics.Of(t) == LessonTopic.General).ToList();
        Assert.True(missing.Count <= titles.Count / 10, string.Join("; ", missing));
    }

    private static IEnumerable<string> Titles(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in node.EnumerateArray()) foreach (string title in Titles(item)) yield return title;
        }
        else if (node.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in node.EnumerateObject())
            {
                if (property.Name.Equals("lessons", StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var lesson in property.Value.EnumerateArray())
                    {
                        if (lesson.TryGetProperty("title", out var title) || lesson.TryGetProperty("Title", out title)) yield return title.GetString()!;
                    }
                }
                else
                {
                    foreach (string title in Titles(property.Value)) yield return title;
                }
            }
        }
    }
}
