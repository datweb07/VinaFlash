using System.Text.Json;
using FluentAssertions;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Ear;
using VinaFlash.Application.Learner.Stories;
using VinaFlash.Application.Speaking;
using Xunit;

namespace VinaFlash.Tests;

/// <summary>Giọng đọc và tranh trong app phải đủ, đúng khóa học và không phình quá hạn.</summary>
public sealed class CourseMediaTests
{
    private static readonly string Raw = Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Mobile", "Resources", "Raw");

    private static JsonElement Course()
    {
        string path = Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Infrastructure.Server", "Persistence", "Seed", "course-48-vi.json");
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
    }

    private static IEnumerable<JsonElement> Lessons() => Course().GetProperty("units").EnumerateArray().SelectMany(u => u.GetProperty("lessons").EnumerateArray());

    private static IEnumerable<(string Front, string Back)> Words() =>
        Lessons().SelectMany(l => l.GetProperty("vocabulary").EnumerateArray()).Select(w => (w.GetProperty("frontText").GetString()!, w.GetProperty("backText").GetString()!));

    private static async Task<T> ReadAsync<T>(string file, Func<Stream, Task<T>> read)
    {
        await using var json = File.OpenRead(Path.Combine(Raw, file));
        return await read(json);
    }

    private static Task<VoiceBook> Voice() => ReadAsync(Path.Combine("voice", "index.json"), s => VoiceBook.ReadAsync(s));

    /// <summary>Sửa chữ trong khóa học thì chạy lại: python tools/voice/build.py</summary>
    [Fact]
    public async Task EveryLineTheCourseReadsAloud_HasItsFile()
    {
        var book = await Voice();
        var missing = new List<string>();
        foreach (var (front, _) in Words())
        {
            if (book.Find(front) is null) missing.Add(front);
            if (book.Find(front, rate: 0.55) is null) missing.Add($"{front} (chậm)");
        }

        foreach (var lesson in Lessons())
        {
            missing.AddRange(lesson.GetProperty("vocabulary").EnumerateArray().Select(w => w.GetProperty("exampleSentence").GetString()!).Where(s => book.Find(s) is null));
            foreach (var exercise in lesson.GetProperty("exercises").EnumerateArray())
            {
                var payload = exercise.GetProperty("payload");
                foreach (string key in new[] { "audioText", "ttsText", "targetSentence" })
                    if (payload.TryGetProperty(key, out var text) && text.GetString() is { Length: > 0 } line && book.Find(line) is null) missing.Add(line);
                if (exercise.GetProperty("type").GetString() == "TranslateEnToVi" && book.Find(payload.GetProperty("sourceText").GetString()!) is null) missing.Add(payload.GetProperty("sourceText").GetString()!);
            }
        }

        foreach (var line in RealEar.All)
        {
            if (book.Find(line.Clear, "en-GB") is null) missing.Add($"{line.Clear} (en-GB)");
            if (book.Find(line.Fast, "en-US", 1.1) is null) missing.Add(line.Fast);
        }

        missing.Should().BeEmpty();
    }

    [Fact]
    public async Task VoiceFiles_AreExactlyTheListedOnes_AndStaySmall()
    {
        var files = Directory.GetFiles(Path.Combine(Raw, "voice"), "*.aac");
        files.Select(Path.GetFileNameWithoutExtension).Order().Should().Equal((await Voice()).Files.Distinct().Order());
        files.Should().OnlyContain(f => new FileInfo(f).Length > 400);
        files.Sum(f => new FileInfo(f).Length).Should().BeLessThan(6_000_000, "app chỉ được nặng thêm tối đa 6 MB");
    }

    [Fact]
    public async Task WordTimings_PointAtRealWords_InOrder()
    {
        var book = await Voice();
        foreach (string line in Words().Select(w => w.Front).Concat(RealEar.All.Select(l => l.Clear)))
        {
            var words = book.Find(line)!.Words;
            words.Should().NotBeEmpty();
            words.Should().OnlyContain(w => w.Start >= 0 && w.Length > 0 && w.Start + w.Length <= line.Length);
            words.Select(w => w.Milliseconds).Should().BeInAscendingOrder();
        }
    }

    [Fact]
    public async Task Pictures_FollowTheMeaningTaughtInTheCourse_AndNoTwoWordsShareOne()
    {
        var book = await ReadAsync("pictures.json", s => PictureBook.ReadAsync(s));
        var drawn = Words().Where(w => book.Find(w.Front, w.Back) is not null).DistinctBy(w => w.Front).ToList();
        drawn.Should().HaveCount(book.Files.Count());
        book.Files.Should().OnlyHaveUniqueItems();
        book.Find("right", "bên phải").Should().Be("right");
        book.Find("right", "đúng").Should().BeNull("thẻ tự tạo mang nghĩa khác thì không được có tranh sai");
        book.Find("agree", "đồng ý").Should().BeNull();
        var expected = book.Files.Concat(GrowingStories.All.Select(s => $"story-{s.Id}")).Order();
        var files = Directory.GetFiles(Path.Combine(Raw, "pictures"), "*.png");
        files.Select(Path.GetFileNameWithoutExtension).Order().Should().Equal(expected);
        files.Sum(f => new FileInfo(f).Length).Should().BeLessThan(900_000);
    }
}
