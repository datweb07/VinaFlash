using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Repositories;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Persistence.Seed;
using VinaFlash.Tests.Integration;

namespace VinaFlash.Tests;

/// <summary>Không câu hỏi nào được làm người học kẹt giữa bài: dạng nào cũng có chỗ trả lời, có cách chấm và đi tiếp được.</summary>
public sealed class ExercisePlayabilityTests(VinaFlashApiFactory factory) : IClassFixture<VinaFlashApiFactory>
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private static readonly AnswerGradingService Grader = new();
    private static readonly ErrorCorrectionPayload Meeting = new("The meeting starts in Monday morning.", "in", ["The meeting starts on Monday morning.", "on"], "Dùng 'on' trước thứ.");

    private static string ViewModel(string name) =>
        File.ReadAllText(Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Mobile", "ViewModels", $"{name}.cs"));

    public static IEnumerable<object[]> Types => Enum.GetValues<ExerciseType>().Select(type => new object[] { type });

    [Theory]
    [MemberData(nameof(Types))]
    public void EveryType_HasAnInput_AndBothScreensHandleIt(ExerciseType type)
    {
        var input = ExerciseInput.For(type);
        Assert.NotNull(input);

        // Trang bài học: có nhánh dựng câu và nhánh chấm
        string lesson = ViewModel("LessonPlayerViewModel");
        string load = Between(lesson, "private void LoadCurrentExercise()", "private async Task ToggleSpeakingListenAsync()");
        string grade = Between(lesson, "private void CheckAnswer()", "private void MarkChoiceStates(");
        Assert.Contains($"case ExerciseType.{type}:", load);
        Assert.Contains($"ExerciseType.{type}", grade);

        if (input is AnswerInput.MatchPairs or AnswerInput.Speaking) return;
        string practice = ViewModel("PracticeCenterViewModel");
        Assert.Contains($"case ExerciseType.{type}:", Between(practice, "private void LoadCurrentQuestion()", "public event Action<AnswerReport>? AnswerChecked"));
        Assert.Contains($"ExerciseType.{type}", Between(practice, "private void CheckCurrentQuestion()", "IsQuestionChecked = true;"));

        static string Between(string text, string from, string to)
        {
            int start = text.IndexOf(from, StringComparison.Ordinal), end = text.IndexOf(to, start, StringComparison.Ordinal);
            Assert.True(start >= 0 && end > start, $"không tìm thấy đoạn {from}");
            return text[start..end];
        }
    }

    [Fact]
    public void NoScreen_MarksAnUnknownQuestionAsCorrect()
    {
        foreach (string name in new[] { "LessonPlayerViewModel", "PracticeCenterViewModel" })
        {
            Assert.DoesNotMatch(@"new AnswerGradeResult\(AnswerGradeStatus\.Correct", ViewModel(name));
        }
    }

    [Fact]
    public async Task EverySeededQuestion_CanBeAnswered_AndItsOwnAnswerIsRight()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var seeded = (await db.Exercises.AsNoTracking().Select(e => new { e.Type, e.PayloadJson }).ToListAsync()).Select(e => (e.Type, e.PayloadJson)).ToList();

        // Khóa mẫu bây giờ đã đủ chương nên bộ nạp không thêm gì; máy chủ nạp từ bản cũ thì đã có. Dựng lại đúng tình huống đó
        seeded.AddRange(await SeedOldCourseAsync());
        Assert.Contains(seeded, e => e.Type == ExerciseType.ErrorCorrection);
        Assert.Contains(seeded, e => e.Type == ExerciseType.GuidedTranslation);

        var all = seeded.Concat(FromFile("course-48-vi.json")).Concat(FromFile("sample-course-vi.json")).ToList();
        Assert.True(all.Count > 500, $"chỉ đọc được {all.Count} câu");
        foreach (var (type, payload) in all)
        {
            Assert.True(ExerciseInput.IsPlayable(type, payload), $"{type}: {payload}");
            if (type is ExerciseType.Speaking) continue;
            Assert.True(SolveWithOwnAnswer(type, payload).Status == AnswerGradeStatus.Correct, $"{type}: {payload}");
        }
    }

    private static async Task<List<(ExerciseType, string)>> SeedOldCourseAsync()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var services = new ServiceCollection().AddDbContext<AppDbContext>(o => o.UseSqlite(connection)).BuildServiceProvider();
        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.Courses.Add(new Course { Id = Guid.NewGuid(), Slug = "cu", Title = "Khóa cũ", Status = ContentStatus.Published });
            await db.SaveChangesAsync();
        }

        await RichContentSeeder.SeedAsync(services);
        using var after = services.CreateScope();
        var rows = await after.ServiceProvider.GetRequiredService<AppDbContext>().Exercises.Select(e => new { e.Type, e.PayloadJson }).ToListAsync();
        return rows.Select(e => (e.Type, e.PayloadJson)).ToList();
    }

    private static IEnumerable<(ExerciseType Type, string PayloadJson)> FromFile(string file)
    {
        string path = Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Infrastructure.Server", "Persistence", "Seed", file);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("units").EnumerateArray()
            .SelectMany(u => u.GetProperty("lessons").EnumerateArray())
            .SelectMany(l => l.GetProperty("exercises").EnumerateArray())
            .Select(e => (Enum.Parse<ExerciseType>(e.GetProperty("type").GetString()!), e.GetProperty("payload").GetRawText())).ToList();
    }

    private static AnswerGradeResult SolveWithOwnAnswer(ExerciseType type, string payload)
    {
        T Read<T>() => JsonSerializer.Deserialize<T>(payload, Json)!;
        switch (type)
        {
            case ExerciseType.MultipleChoice: { var p = Read<MultipleChoicePayload>(); return Grader.GradeMultipleChoice(p.CorrectIndex, p.CorrectIndex, p.Options); }
            case ExerciseType.ListenChoose: { var p = Read<ListenChoosePayload>(); return Grader.GradeMultipleChoice(p.CorrectIndex, p.CorrectIndex, p.Options); }
            case ExerciseType.TranslateEnToVi or ExerciseType.TranslateViToEn: { var p = Read<TranslatePayload>(); return Grader.GradeTextAnswer(p.AcceptedAnswers[^1], p.AcceptedAnswers); }
            case ExerciseType.FillBlank: { var p = Read<FillBlankPayload>(); return Grader.GradeTextAnswer(p.AcceptedAnswers[^1], p.AcceptedAnswers); }
            case ExerciseType.ListenAndType: { var p = Read<ListenAndTypePayload>(); return Grader.GradeTextAnswer(p.AcceptedAnswers[^1], p.AcceptedAnswers); }
            case ExerciseType.WordOrder: { var p = Read<WordOrderPayload>(); return Grader.GradeWordOrder(p.CorrectTokens, p.CorrectTokens); }
            case ExerciseType.MatchPairs: { var p = Read<MatchPairsPayload>(); return Grader.GradeMatchPairs(p.Pairs.ToDictionary(x => x.Left, x => x.Right), p.Pairs); }
            case ExerciseType.GuidedTranslation: { var p = Read<GuidedTranslationPayload>(); return Grader.GradeTextAnswer(p.AcceptedAnswers[^1], p.AcceptedAnswers); }
            case ExerciseType.ErrorCorrection:
            {
                var p = Read<ErrorCorrectionPayload>();
                Assert.Equal(AnswerGradeStatus.Incorrect, Grader.GradeErrorCorrection(p.IncorrectSentence, p).Status);
                return Grader.GradeErrorCorrection(p.AcceptedCorrections[^1], p);
            }
            default: throw new InvalidOperationException($"Chưa biết giải dạng {type}");
        }
    }

    [Theory]
    [InlineData((ExerciseType)99, """{"targetSentence":"Hello"}""")]
    [InlineData(ExerciseType.MultipleChoice, "{hỏng")]
    [InlineData(ExerciseType.MultipleChoice, """{"options":["A","B"],"correctIndex":5}""")]
    [InlineData(ExerciseType.TranslateEnToVi, """{"sourceText":"Hello"}""")]
    [InlineData(ExerciseType.ErrorCorrection, """{"incorrectSentence":"He go"}""")]
    [InlineData(ExerciseType.GuidedTranslation, """{"sourceTextVi":"Chào","acceptedAnswers":[]}""")]
    [InlineData(ExerciseType.WordOrder, "")]
    public void UnknownOrBrokenQuestions_AreLeftOut(ExerciseType type, string payload) => Assert.False(ExerciseInput.IsPlayable(type, payload));

    [Theory]
    [InlineData("The meeting starts on Monday morning", AnswerGradeStatus.Correct)]
    [InlineData("ON", AnswerGradeStatus.Correct)]
    [InlineData("The meeting starts on Monday mornin", AnswerGradeStatus.AlmostCorrect)]
    [InlineData("The meeting starts in Monday morning.", AnswerGradeStatus.Incorrect)] // chép lại câu sai
    [InlineData("The meeting starts at Monday morning", AnswerGradeStatus.Incorrect)] // đổi sang lỗi khác
    [InlineData("in", AnswerGradeStatus.Incorrect)]
    [InlineData("", AnswerGradeStatus.Incorrect)]
    public void ErrorCorrection_DoesNotForgiveTheVeryMistake(string typed, AnswerGradeStatus expected)
    {
        var grade = Grader.GradeErrorCorrection(typed, Meeting);
        Assert.Equal(expected, grade.Status);
        if (expected == AnswerGradeStatus.Incorrect) Assert.Equal(Meeting.AcceptedCorrections[0], grade.CanonicalAnswer);
    }

    [Fact]
    public void GuidedHints_BuildTheSentence()
    {
        string typed = new[] { "Let's", "schedule", "a meeting", "tomorrow" }.Aggregate(string.Empty, GuidedTranslationPayload.Append);
        Assert.Equal(AnswerGradeStatus.Correct, Grader.GradeTextAnswer(typed, ["Let's schedule a meeting tomorrow."]).Status);
    }

    [Fact]
    public void Practice_OnlyPicksQuestionsItCanShow()
    {
        TaggedExerciseCandidate Make(ExerciseType type, string payload) =>
            new(Guid.NewGuid(), type, "?", null, payload, SkillType.Vocabulary, CefrLevel.A1, "Chung", null, false, 0, 0);
        var wanted = Make(ExerciseType.ErrorCorrection, JsonSerializer.Serialize(Meeting));
        var picked = PracticeSessionSelector.SelectQuestions(
        [
            Make(ExerciseType.MatchPairs, """{"pairs":[{"left":"a","right":"b"},{"left":"c","right":"d"}]}"""),
            Make(ExerciseType.Speaking, """{"targetSentence":"Hello"}"""),
            Make((ExerciseType)99, "{}"),
            wanted
        ], new PracticeSessionRequest(PracticeMode.SmartDaily, DurationMinutes: 5));
        Assert.Equal(wanted.ExerciseId, Assert.Single(picked).ExerciseId);
    }

    // ----- Số liệu ở hai nơi phải khớp -----

    [Fact]
    public async Task LocalXp_FollowsTheServer_PlusWhatIsNotSentYet()
    {
        string path = Path.Combine(Path.GetTempPath(), $"vinaflash_xp_{Guid.NewGuid():N}.db3");
        await using (var db = new LocalDbContext(new LocalDatabaseOptions(path)))
        {
            var clock = new SystemDateTimeProvider();
            var repo = new SqliteLearningRepository(db, new SqliteDeckRepository(db, clock), new SqliteCardRepository(db, clock), new XpStreakCalculator(), clock);
            var lesson = (await repo.GetCourseDetailAsync((await repo.GetCoursesAsync())[0].Id))!.Units[0].Lessons[0];
            var saved = await repo.RecordAttemptLocallyAsync(lesson.Id, 8, 8, 0, 50);
            var remote = new SyncUserProfileStatsDto(10, 1, 1, 20, "Asia/Ho_Chi_Minh", null, 5, DateTime.UtcNow);

            await repo.ApplyRemoteProfileStatsAsync(remote);
            Assert.Equal(10 + saved.ProvisionalXpAwarded, (await repo.GetProfileStatsAsync()).TotalXp);

            // Đã gửi, máy chủ chốt thấp hơn điểm tạm tính một điểm: máy phải theo
            await repo.MarkAttemptsSyncedAsync([saved.AttemptId]);
            await repo.ApplyRemoteProfileStatsAsync(remote with { TotalXp = saved.ProvisionalXpAwarded - 1 });
            Assert.Equal(saved.ProvisionalXpAwarded - 1, (await repo.GetProfileStatsAsync()).TotalXp);
        }

        File.Delete(path);
    }

    // ----- Không để lỗi mạng làm văng app -----

    [Fact]
    public void AsyncVoid_LivesOnlyInSafely()
    {
        string mobile = Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Mobile");
        var risky = new[] { "Views", "Components", "ViewModels", "Services" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(mobile, folder), "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Contains("DevTools") && Path.GetFileName(path) != "Safely.cs")
            .Where(path => Regex.IsMatch(File.ReadAllText(path), @"\basync void\b|new Command(<\w+>)?\(async\b|\+= async\b"))
            .Select(Path.GetFileName);
        Assert.Empty(risky);
    }

    [Fact]
    public void AsyncLambdas_NeverBecomeAsyncVoid()
    {
        // Đưa lambda async vào tham số kiểu Action thì trình biên dịch lặng lẽ tạo ra async void: lỗi lọt ra là Windows tắt app
        string mobile = Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Mobile");
        var sources = new[] { "Views", "Components", "ViewModels", "Services", "Platforms" }
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(mobile, folder), "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Contains("DevTools") && Path.GetFileName(path) != "Safely.cs")
            .ToDictionary(path => path, File.ReadAllText);
        string all = string.Join('\n', sources.Values);
        var takesAction = Regex.Matches(all, @"\b(\w+)\([^()]*\bAction(<\w+>)? \w+").Select(m => m.Groups[1].Value).ToHashSet();
        var takesTask = Regex.Matches(all, @"\b(\w+)\([^()]*\bFunc<(\w+, )?Task> \w+").Select(m => m.Groups[1].Value);
        takesAction.ExceptWith(takesTask); // có bản nhận Func<Task> thì C# tự chọn bản đó
        takesAction.UnionWith(["Dispatch", "DispatchDelayed", "BeginInvokeOnMainThread", "TryEnqueue"]);
        string risky = $@"\b({string.Join('|', takesAction)})\((?:[^;{{}}>]*[,(] ?)?async\b";
        Assert.Contains("Touchable", all);
        Assert.Matches(risky, "Dispatcher.Dispatch(async () => await X());");
        Assert.Empty(sources.Where(s => Regex.IsMatch(s.Value, risky)).Select(s => $"{Path.GetFileName(s.Key)}: {Regex.Match(s.Value, risky).Value}"));
    }

    // ----- Hình vẽ -----

    [Fact]
    public void ScaledDrawings_ClipBeforeScaling()
    {
        // Trên Windows, ClipPath sau Scale chỉ giữ lại một góc của hình: ảnh đại diện từng mất gần hết
        string mobile = Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Mobile");
        var direct = Directory.EnumerateFiles(mobile, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && File.ReadAllText(path).Contains(".ClipPath("))
            .Select(Path.GetFileName).Order();
        Assert.Equal(["PairPicture.cs", "ScaledClip.cs"], direct);
    }

    [Fact]
    public void Svgs_UseOnlyWhatTheAndroidRasterizerDraws()
    {
        string images = Path.Combine(EffectsTests.RepoRoot(), "src", "VinaFlash.Mobile", "Resources", "Images");
        var bad = Directory.EnumerateFiles(images, "*.svg")
            .Where(path => Regex.IsMatch(File.ReadAllText(path), @"<(filter|mask|style|image|foreignObject)\b|\bclass=|currentColor"))
            .Select(Path.GetFileName);
        Assert.Empty(bad);
    }

    [Fact]
    public void Choices_AreMixed_AndTheRightAnswerFollows()
    {
        var payload = new MultipleChoicePayload(["đúng", "sai 1", "sai 2", "sai 3"], 0);
        var mixed = Enumerable.Range(0, 200).Select(_ => payload.Shuffled()).ToList();

        Assert.All(mixed, m => Assert.Equal("đúng", m.Options[m.CorrectIndex]));
        Assert.All(mixed, m => Assert.Equal(payload.Options.Order(), m.Options.Order()));
        Assert.Equal(4, mixed.Select(m => m.CorrectIndex).Distinct().Count());
    }
}
