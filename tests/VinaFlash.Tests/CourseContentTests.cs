using System.Text.Json;
using VinaFlash.Application.Validators;
using VinaFlash.Domain.Enums;
using Xunit;

namespace VinaFlash.Tests;

/// <summary>Kiểm tra giáo trình 48 bài (mục tiêu tối thiểu trước khi phát hành rộng).</summary>
public class CourseContentTests
{
    private static readonly JsonElement Course = Load("course-48-vi.json");
    private static readonly JsonElement Sample = Load("sample-course-vi.json");

    private static JsonElement Load(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VinaFlash.sln"))) dir = dir.Parent;
        var path = Path.Combine(dir!.FullName, "src", "VinaFlash.Infrastructure.Server", "Persistence", "Seed", file);
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
    }

    private static List<JsonElement> Items(JsonElement parent, string name) => parent.GetProperty(name).EnumerateArray().ToList();
    private static string Text(JsonElement e, string name) => e.GetProperty(name).GetString() ?? "";
    private static List<JsonElement> Lessons(JsonElement course) => Items(course, "units").SelectMany(u => Items(u, "lessons")).ToList();

    [Fact]
    public void Course_HasEightUnitsOfSixLessons()
    {
        var units = Items(Course, "units");
        Assert.Equal(8, units.Count);
        Assert.All(units, u => Assert.Equal(6, Items(u, "lessons").Count));
        Assert.All(units, u => Assert.StartsWith("Ôn tập", Text(Items(u, "lessons")[^1], "title").Split(": ", 2)[0]));
    }

    [Fact]
    public void Lessons_HaveEnoughVariedExercises_WithListeningAndSpeaking()
    {
        foreach (var lesson in Lessons(Course))
        {
            var types = Items(lesson, "exercises").Select(e => Enum.Parse<ExerciseType>(Text(e, "type"))).ToList();
            var title = Text(lesson, "title");
            Assert.True(types.Count is >= 10 and <= 14, $"{title}: {types.Count} câu");
            Assert.True(types.Distinct().Count() >= 5, $"{title}: thiếu dạng bài");
            Assert.True(types.Contains(ExerciseType.Speaking), $"{title}: thiếu câu nói");
            Assert.True(types.Contains(ExerciseType.ListenChoose) || types.Contains(ExerciseType.ListenAndType), $"{title}: thiếu câu nghe");
            Assert.NotEmpty(Items(lesson, "vocabulary"));
        }
    }

    [Fact]
    public void Exercises_AreValidAndUnambiguous()
    {
        foreach (var e in Lessons(Course).SelectMany(l => Items(l, "exercises")))
        {
            var type = Enum.Parse<ExerciseType>(Text(e, "type"));
            var payload = e.GetProperty("payload");
            var (ok, error) = ExercisePayloadValidator.Validate(type, payload.GetRawText());
            var where = $"{Text(e, "id")} {payload.GetRawText()}";
            Assert.True(ok, $"{where}: {error}");

            foreach (var list in new[] { "options", "choices" })
                if (payload.TryGetProperty(list, out var values))
                {
                    var all = values.EnumerateArray().Select(v => v.GetString()!.ToLowerInvariant()).ToList();
                    Assert.True(all.Distinct().Count() == all.Count, $"{where}: lựa chọn trùng nhau");
                }

            if (type == ExerciseType.MatchPairs)
            {
                var pairs = Items(payload, "pairs");
                Assert.Equal(pairs.Count, pairs.Select(p => Text(p, "left")).Distinct().Count());
                Assert.Equal(pairs.Count, pairs.Select(p => Text(p, "right")).Distinct().Count());
            }
        }
    }

    [Fact]
    public void Ids_AreUnique_AndDoNotCollideWithSampleCourse()
    {
        static IEnumerable<string> Ids(JsonElement course) =>
            Items(course, "units").Select(u => Text(u, "id"))
                .Concat(Lessons(course).Select(l => Text(l, "id")))
                .Concat(Lessons(course).SelectMany(l => Items(l, "exercises")).Select(e => Text(e, "id")))
                .Append(Text(course, "id"));

        var ids = Ids(Course).Concat(Ids(Sample)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.NotEqual(Text(Sample, "slug"), Text(Course, "slug"));
    }
}
