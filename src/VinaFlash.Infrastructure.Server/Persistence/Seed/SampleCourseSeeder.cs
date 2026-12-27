using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Validators;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Persistence.Seed;

/// <summary>
/// Seed khóa học mẫu "Tiếng Anh cơ bản cho người Việt" từ file JSON nhúng (2 chương x 3 bài x 8 bài tập),
/// kèm danh sách thành tích và cấu hình mặc định (heartsEnabled = false).
/// Chạy idempotent: chỉ thêm nếu slug/code/key chưa tồn tại.
/// </summary>
public static class SampleCourseSeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await SeedDefaultSettingsAsync(db, ct);
        await SeedDefaultAchievementsAsync(db, ct);
        await SeedCourseAsync(db, "sample-course-vi.json", ContentStatus.Published, ct);
        // Giáo trình 48 bài nằm ở trạng thái chờ duyệt: người học chưa thấy cho tới khi quản trị viên duyệt và xuất bản
        await SeedCourseAsync(db, "course-48-vi.json", ContentStatus.InReview, ct);
    }

    private static async Task SeedDefaultSettingsAsync(AppDbContext db, CancellationToken ct)
    {
        var defaults = new (string Key, string ValueJson, string Description)[]
        {
            ("heartsEnabled", "false", "Bật/tắt hệ thống tim (hearts). Mặc định TẮT."),
            ("dailyGoalOptions", "[10,20,30,50]", "Các mức mục tiêu XP hằng ngày cho người học chọn."),
            ("dailyXpCapPerLesson", "40", "Trần XP tối đa người dùng có thể nhận cho cùng 1 bài học trong 1 ngày.")
        };

        bool changed = false;
        foreach (var (key, valueJson, desc) in defaults)
        {
            bool exists = await db.AppSettings.IgnoreQueryFilters().AnyAsync(s => s.Key == key, ct);
            if (!exists)
            {
                db.AppSettings.Add(new AppSetting
                {
                    Key = key,
                    ValueJson = valueJson,
                    Description = desc
                });
                changed = true;
            }
        }

        if (changed)
        {
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedDefaultAchievementsAsync(AppDbContext db, CancellationToken ct)
    {
        var defaults = new Achievement[]
        {
            new() { Code = "FIRST_LESSON", Title = "Khởi đầu thuận lợi", Description = "Hoàn thành bài học đầu tiên.", IconName = "flag", RuleType = AchievementRuleType.LessonsCompleted, Threshold = 1 },
            new() { Code = "FIVE_LESSONS", Title = "Người học chăm chỉ", Description = "Hoàn thành 5 bài học.", IconName = "book", RuleType = AchievementRuleType.LessonsCompleted, Threshold = 5 },
            new() { Code = "PERFECT_LESSON", Title = "Hoàn hảo 100%", Description = "Đạt 100% độ chính xác trong một bài học.", IconName = "award", RuleType = AchievementRuleType.PerfectLessons, Threshold = 1 },
            new() { Code = "XP_100", Title = "Tích lũy 100 XP", Description = "Đạt tổng cộng 100 XP.", IconName = "zap", RuleType = AchievementRuleType.TotalXp, Threshold = 100 },
            new() { Code = "STREAK_3", Title = "Chuỗi 3 ngày", Description = "Duy trì chuỗi học 3 ngày liên tiếp.", IconName = "flame", RuleType = AchievementRuleType.StreakDays, Threshold = 3 },
            new() { Code = "STREAK_7", Title = "Tuần lễ vàng", Description = "Duy trì chuỗi học 7 ngày liên tiếp.", IconName = "trophy", RuleType = AchievementRuleType.StreakDays, Threshold = 7 }
        };

        bool changed = false;
        foreach (var item in defaults)
        {
            bool exists = await db.Achievements.IgnoreQueryFilters().AnyAsync(a => a.Code == item.Code, ct);
            if (!exists)
            {
                db.Achievements.Add(item);
                changed = true;
            }
        }

        if (changed)
        {
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedCourseAsync(AppDbContext db, string fileName, ContentStatus status, CancellationToken ct)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));

        if (resourceName is null)
        {
            return;
        }

        await using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return;
        }

        var seedModel = await JsonSerializer.DeserializeAsync<SeedCourseModel>(stream, JsonOptions, ct);
        if (seedModel is null)
        {
            return;
        }

        bool exists = await db.Courses.IgnoreQueryFilters().AnyAsync(c => c.Slug == seedModel.Slug, ct);
        if (exists)
        {
            await UpdateUntouchedAsync(db, seedModel, ct);
            return;
        }

        var now = DateTime.UtcNow;
        var course = new Course
        {
            Id = seedModel.Id,
            Slug = seedModel.Slug,
            Title = seedModel.Title,
            Description = seedModel.Description,
            Level = seedModel.Level,
            Status = status,
            SortOrder = seedModel.SortOrder,
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var unitSeed in seedModel.Units)
        {
            var unit = new Unit
            {
                Id = unitSeed.Id,
                CourseId = course.Id,
                Title = unitSeed.Title,
                Description = unitSeed.Description,
                Status = status,
                SortOrder = unitSeed.SortOrder,
                CreatedAt = now,
                UpdatedAt = now
            };

            foreach (var lessonSeed in unitSeed.Lessons)
            {
                var lesson = new Lesson
                {
                    Id = lessonSeed.Id,
                    UnitId = unit.Id,
                    Title = lessonSeed.Title,
                    Description = lessonSeed.Description,
                    Status = status,
                    SortOrder = lessonSeed.SortOrder,
                    XpReward = lessonSeed.XpReward,
                    VocabularyJson = lessonSeed.Vocabulary is { Count: > 0 }
                        ? JsonSerializer.Serialize(lessonSeed.Vocabulary)
                        : null,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                foreach (var exSeed in lessonSeed.Exercises)
                {
                    var type = Enum.Parse<ExerciseType>(exSeed.Type, ignoreCase: true);
                    var payloadJson = exSeed.Payload.GetRawText();
                    var (isValid, error) = ExercisePayloadValidator.Validate(type, payloadJson);
                    if (!isValid)
                    {
                        throw new InvalidOperationException($"Seed exercise '{exSeed.Prompt}' không hợp lệ: {error}");
                    }

                    lesson.Exercises.Add(new Exercise
                    {
                        Id = exSeed.Id,
                        LessonId = lesson.Id,
                        Type = type,
                        SortOrder = exSeed.SortOrder,
                        Prompt = exSeed.Prompt,
                        Explanation = exSeed.Explanation,
                        PayloadJson = payloadJson,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }

                unit.Lessons.Add(lesson);
            }

            course.Units.Add(unit);
        }

        db.Courses.Add(course);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Khóa đã có trong database: chỉ thay những câu còn đúng nguyên bản cũ (dấu vân tay nằm trong superseded-questions.json).
    /// Câu đã sửa trong trang quản trị có dấu khác nên được giữ nguyên; chạy lại lần nữa thì không còn gì để thay.
    /// </summary>
    private static async Task UpdateUntouchedAsync(AppDbContext db, SeedCourseModel seed, CancellationToken ct)
    {
        var assembly = Assembly.GetExecutingAssembly();
        string name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("superseded-questions.json", StringComparison.OrdinalIgnoreCase));
        await using var stream = assembly.GetManifestResourceStream(name)!;
        var superseded = (await JsonSerializer.DeserializeAsync<Dictionary<Guid, HashSet<string>>>(stream, JsonOptions, ct))!;

        var latest = seed.Units.SelectMany(u => u.Lessons).SelectMany(l => l.Exercises).Where(e => superseded.ContainsKey(e.Id)).ToDictionary(e => e.Id);
        var ids = latest.Keys.ToList();
        var now = DateTime.UtcNow;
        foreach (var row in await db.Exercises.Where(e => ids.Contains(e.Id)).ToListAsync(ct))
        {
            if (!superseded[row.Id].Contains(QuestionFingerprint.Of(row.Prompt, row.Explanation, row.PayloadJson))) continue;
            var fresh = latest[row.Id];
            row.Prompt = fresh.Prompt;
            row.Explanation = fresh.Explanation;
            row.PayloadJson = fresh.Payload.GetRawText();
            row.MarkUpdated(now);
        }

        // Chương 2 từng đánh số tiếp từ chương 1, trong khi mọi chương khác đếm lại từ đầu. Tên đã được quản trị viên sửa thì giữ nguyên.
        var renamed = seed.Units.SelectMany(u => u.Lessons).Where(l => OldLessonTitles.ContainsKey(l.Title)).ToDictionary(l => l.Id);
        var lessonIds = renamed.Keys.ToList();
        foreach (var lesson in await db.Lessons.Where(l => lessonIds.Contains(l.Id)).ToListAsync(ct))
        {
            if (lesson.Title != OldLessonTitles[renamed[lesson.Id].Title]) continue;
            lesson.Title = renamed[lesson.Id].Title;
            lesson.MarkUpdated(now);
        }

        await db.SaveChangesAsync(ct);
    }

    private static readonly Dictionary<string, string> OldLessonTitles = new()
    {
        ["Bài 1: Đồ ăn & Thức uống"] = "Bài 4: Đồ ăn & Thức uống",
        ["Bài 2: Thời gian & Lịch trình"] = "Bài 5: Thời gian & Lịch trình",
        ["Bài 3: Nơi chốn & Chỉ đường"] = "Bài 6: Nơi chốn & Chỉ đường"
    };

    private sealed record SeedCourseModel(
        Guid Id,
        string Slug,
        string Title,
        string Description,
        string Level,
        int SortOrder,
        List<SeedUnitModel> Units);

    private sealed record SeedUnitModel(
        Guid Id,
        string Title,
        string Description,
        int SortOrder,
        List<SeedLessonModel> Lessons);

    private sealed record SeedLessonModel(
        Guid Id,
        string Title,
        string Description,
        int SortOrder,
        int XpReward,
        List<SeedVocabularyModel>? Vocabulary,
        List<SeedExerciseModel> Exercises);

    private sealed record SeedVocabularyModel(
        string FrontText,
        string BackText,
        string? Phonetic,
        string? ExampleSentence);

    private sealed record SeedExerciseModel(
        Guid Id,
        string Type,
        int SortOrder,
        string Prompt,
        string? Explanation,
        JsonElement Payload);
}
