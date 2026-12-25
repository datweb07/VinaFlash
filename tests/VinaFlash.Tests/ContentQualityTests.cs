using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Personalization;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Persistence.Seed;
using VinaFlash.Tests.Integration;

namespace VinaFlash.Tests;

/// <summary>Nội dung bài học không có lỗi biên tập, và chữ của mọi bài luôn hiện trọn.</summary>
public sealed class ContentQualityTests(VinaFlashApiFactory factory) : IClassFixture<VinaFlashApiFactory>
{
    private static readonly AnswerGradingService Grader = new();
    private static readonly string Seeds = Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Infrastructure.Server", "Persistence", "Seed");

    private sealed record Question(string Id, ExerciseType Type, string Prompt, string? Explanation, string Payload);

    private static List<Question> FromFile(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Seeds, file)));
        return doc.RootElement.GetProperty("units").EnumerateArray()
            .SelectMany(u => u.GetProperty("lessons").EnumerateArray()).SelectMany(l => l.GetProperty("exercises").EnumerateArray())
            .Select(e => new Question(e.GetProperty("id").GetString()!, Enum.Parse<ExerciseType>(e.GetProperty("type").GetString()!), e.GetProperty("prompt").GetString()!,
                e.TryGetProperty("explanation", out var x) ? x.GetString() : null, e.GetProperty("payload").GetRawText())).ToList();
    }

    private static IEnumerable<Question> Files => FromFile("sample-course-vi.json").Concat(FromFile("course-48-vi.json"));

    [Fact]
    public async Task EveryQuestion_PassesTheEditor()
    {
        using var scope = factory.Services.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Exercises.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        var all = Files.Concat(rows.Select(e => new Question(e.Id.ToString(), e.Type, e.Prompt, e.Explanation, e.PayloadJson))).ToList();
        Assert.True(all.Count >= 648);

        var problems = all.SelectMany(q => ContentChecker.Check(q.Type, q.Prompt, q.Explanation, q.Payload).Select(p => $"{q.Id} {q.Type}: {p}")).Distinct().ToList();
        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Fact]
    public async Task PlacementBank_StoriesAndDictionary_AreConsistent()
    {
        foreach (var q in ProficiencyAndAdaptiveEngine.GetDefaultAdaptiveBank())
        {
            Assert.Contains(q.CorrectAnswer, q.Options);
            Assert.Equal(q.Options.Count, q.Options.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var words = await db.DictionaryEntries.AsNoTracking().ToListAsync();
        Assert.NotEmpty(words);
        Assert.Equal(words.Count, words.Select(w => w.Word.Trim().ToLowerInvariant()).Distinct().Count());
    }

    [Theory]
    [InlineData("I'm a student.", "I am a student", true)]
    [InlineData("What's your name", "What is your name?", true)]
    [InlineData("He doesn't eat meat", "He does not eat meat.", true)]
    [InlineData("We have dinner at 7", "We have dinner at seven.", true)]
    [InlineData("I am twenty-five years old", "I am 25 years old", true)]
    [InlineData("Mình có cuộc họp lúc mười giờ", "Tôi có cuộc họp lúc 10 giờ", true)]
    [InlineData("Tôi hai mươi lăm tuổi", "Tôi 25 tuổi", true)]
    [InlineData("Bố của tôi là nông dân", "Bố tôi là nông dân", true)]
    [InlineData("I am not a student.", "I am a student", false)]
    [InlineData("We have dinner at eight", "We have dinner at seven.", false)]
    [InlineData("Nam's book", "Nam is book", false)]
    public void SameMeaning_IsAccepted(string typed, string answer, bool correct) =>
        Assert.Equal(correct, Grader.GradeTextAnswer(typed, [answer]).Status == AnswerGradeStatus.Correct);

    [Theory]
    [InlineData(ExerciseType.FillBlank, """{"sentenceWithBlank":"I go ___ bed.","acceptedAnswers":["to"],"choices":["To","in"]}""", "không viết hoa")]
    [InlineData(ExerciseType.FillBlank, """{"sentenceWithBlank":"I go ___ bed.","acceptedAnswers":["to"],"choices":["at","in"]}""", "không nằm trong")]
    [InlineData(ExerciseType.FillBlank, """{"sentenceWithBlank":"I go ___ bed.","acceptedAnswers":["to"],"choices":["to","in"],"hint":"Dùng to"}""", "Gợi ý chứa")]
    [InlineData(ExerciseType.FillBlank, """{"sentenceWithBlank":"I ___ here and she ___ there.","acceptedAnswers":["am"],"choices":["am","is"]}""", "không đủ từ")]
    [InlineData(ExerciseType.WordOrder, """{"sourceText":"x","correctTokens":["i","am","Here"]}""", "phải viết hoa")]
    [InlineData(ExerciseType.WordOrder, """{"sourceText":"x","correctTokens":["We","go"],"distractorTokens":["go"]}""", "trùng với một từ")]
    [InlineData(ExerciseType.MultipleChoice, """{"options":["Cat","cat"],"correctIndex":0}""", "trùng nhau")]
    [InlineData(ExerciseType.MultipleChoice, """{"options":["a  cat","a dog"],"correctIndex":0}""", "thừa dấu cách")]
    public void Editor_CatchesMistakes(ExerciseType type, string payload, string says) =>
        Assert.Contains(ContentChecker.Check(type, "Chọn câu đúng", null, payload), i => i.Contains(says));

    [Fact]
    public void Blanks_FollowTheSentence()
    {
        var start = BlankSentence.Parse("___ are you? I am ___.");
        Assert.Equal(2, start.BlankCount);
        Assert.True(start.StartsSentence(0));
        Assert.False(start.StartsSentence(1));
        Assert.Equal("How are you? I am fine.", start.Fill(["how", "fine"]));
        Assert.Equal(["How", "What"], BlankSentence.Parse("___ are you?").Show(["how", "What"]));
        Assert.Equal(["at", "in"], BlankSentence.Parse("Go to bed ___ ten.").Show(["at", "in"]));
        Assert.False(BlankSentence.Parse("This is Mr. ___.").StartsSentence(0));
        Assert.True(BlankSentence.Parse("Hi! ___ is Lan.").StartsSentence(0));
        // Dấu câu đi liền chỗ trống, không rơi xuống dòng một mình
        Assert.Equal(2, start.Chunks[^1].Count);
        Assert.Equal(AnswerGradeStatus.Correct, Grader.GradeTextAnswer(BlankSentence.Join(["am", "is"]), ["am, is"]).Status);
    }

    [Fact]
    public async Task ExistingDatabase_GetsNewQuestions_ButKeepsTheOwnersEdits()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Guid untouched = Guid.Parse(FromFile("sample-course-vi.json")[37].Id), edited = Guid.Parse(FromFile("sample-course-vi.json")[70].Id);
        var a = await db.Exercises.SingleAsync(e => e.Id == untouched);
        var b = await db.Exercises.SingleAsync(e => e.Id == edited);
        var (aNow, bNow) = (a.Explanation, b.Explanation);
        a.Explanation = "\"In the afternoon\" = vào buổi chiều."; // đúng nguyên bản đã phát hành
        b.Explanation = "Tôi tự viết lại trong trang quản trị.";
        await db.SaveChangesAsync();
        try
        {
            await SampleCourseSeeder.SeedAsync(factory.Services);
            db.ChangeTracker.Clear();
            a = await db.Exercises.SingleAsync(e => e.Id == untouched);
            b = await db.Exercises.SingleAsync(e => e.Id == edited);
            Assert.Equal(aNow, a.Explanation);
            Assert.Equal("Tôi tự viết lại trong trang quản trị.", b.Explanation);

            var stamp = a.UpdatedAt;
            await SampleCourseSeeder.SeedAsync(factory.Services);
            db.ChangeTracker.Clear();
            Assert.Equal(stamp, (await db.Exercises.SingleAsync(e => e.Id == untouched)).UpdatedAt);
        }
        finally
        {
            db.ChangeTracker.Clear();
            (await db.Exercises.SingleAsync(e => e.Id == edited)).Explanation = bNow;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public void SupersededList_NeverMatchesCurrentQuestions()
    {
        var old = JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(Path.Combine(Seeds, "superseded-questions.json")))!;
        var now = Files.ToDictionary(q => q.Id, q => QuestionFingerprint.Of(q.Prompt, q.Explanation, q.Payload));
        Assert.All(old, o => Assert.DoesNotContain(now[o.Key], o.Value));
    }

    /// <summary>
    /// Vẽ mọi từ bằng đúng phông của app ở bốn cỡ chữ và năm mật độ màn hình. Bề rộng app dành ra, đổi sang điểm ảnh, luôn đủ cho chữ thật:
    /// thiếu dù một phần điểm ảnh là chữ cái cuối bị cắt ("bed" thành "be").
    /// </summary>
    [Fact]
    public void EveryWord_FitsItsTile_AtEveryTextSize()
    {
        using var face = SKTypeface.FromFile(Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Mobile", "Resources", "Fonts", "Nunito-ExtraBold.ttf"));
        var words = Files.SelectMany(q => Texts(JsonDocument.Parse(q.Payload).RootElement)).SelectMany(t => t.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Distinct().ToList();
        Assert.Contains("bed", words);
        Assert.True(words.Count > 800, $"{words.Count} từ");
        foreach (double scale in new[] { 0.85, 1, 1.3, 2 })
        foreach (double density in new[] { 1.5, 1.7, 2, 2.625, 3 })
        {
            using var font = new SKFont(face, (float)(16 * scale * density));
            foreach (string word in words)
            {
                double drawn = font.MeasureText(word), room = TextRoom.Widen(drawn / density, double.PositiveInfinity);
                Assert.True(Math.Floor(room * density) >= Math.Ceiling(drawn), $"{word} ở {scale:P0}, mật độ {density}");
                // Ô hẹp nhất là ô ghép cặp trên máy rộng 320: từ dài thì chữ thu lại chứ không ngắt đôi
                double fitted = TextRoom.Fit(17 * scale, drawn / density * 17 / 16, 100);
                Assert.True(drawn / density * 17 / 16 * fitted / (17 * scale) <= 100.01 || fitted <= 17 * scale / 2, word);
            }
        }

        static IEnumerable<string> Texts(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.String => [e.GetString()!],
            JsonValueKind.Array => e.EnumerateArray().SelectMany(Texts),
            JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Texts(p.Value)),
            _ => []
        };
    }
}
