using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Practice;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Persistence.Seed;

/// <summary>
/// Tự động gắn thẻ kỹ năng, CEFR, chủ đề và thẻ giải thích ngữ pháp Anh-Việt cho các Exercise hiện có (idempotent).
/// Tái sử dụng 100% ngân hàng Exercise thay vì tạo bảng câu hỏi trùng lặp.
/// </summary>
public static class PracticeTagSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;

        var existingTagExerciseIds = (await db.ExerciseTags
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(t => t.ExerciseId)
            .ToListAsync(ct)).ToHashSet();

        var exercises = await db.Exercises
            .AsNoTracking()
            .Include(e => e.Lesson)
            .ThenInclude(l => l!.Unit)
            .Where(e => e.Lesson != null && e.Lesson.Unit != null)
            .ToListAsync(ct);

        int added = 0;
        foreach (var ex in exercises)
        {
            if (existingTagExerciseIds.Contains(ex.Id)) continue;

            var skill = PracticeSessionSelector.InferSkillFromExerciseType(ex.Type);
            int unitOrder = ex.Lesson!.Unit!.SortOrder;
            var cefr = unitOrder <= 4 ? CefrLevel.A1 : CefrLevel.A2;
            string topic = ex.Lesson.Unit.Title.Length > 100
                ? ex.Lesson.Unit.Title[..100]
                : ex.Lesson.Unit.Title;

            (string? gTitle, string? gBody, string? gEn, string? gVi) = skill == SkillType.Grammar
                ? BuildGrammarTip(ex.Type, topic)
                : (null, null, null, null);

            db.ExerciseTags.Add(new ExerciseTag
            {
                ExerciseId = ex.Id,
                Skill = skill,
                CefrLevel = cefr,
                Topic = topic,
                GrammarNoteTitle = gTitle,
                GrammarNoteBody = gBody,
                GrammarExampleEn = gEn,
                GrammarExampleVi = gVi,
                CreatedAt = now,
                UpdatedAt = now
            });
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(ct);
        }
    }

    private static (string Title, string Body, string ExampleEn, string ExampleVi) BuildGrammarTip(
        ExerciseType type,
        string topic)
    {
        if (type == ExerciseType.FillBlank)
        {
            return (
                "Cấu trúc điền động từ & giới từ cơ bản",
                "Chú ý chia động từ to-be (am / is / are) và động từ thường theo chủ ngữ số ít hay số nhiều (he/she/it thêm -s/-es ở hiện tại đơn).",
                "She is a teacher and she works at a local school.",
                "Cô ấy là giáo viên và cô ấy làm việc ở một trường học địa phương."
            );
        }

        return (
            $"Trật tự từ trong câu tiếng Anh ({topic})",
            "Câu khẳng định tiếng Anh thường theo trật tự Chủ ngữ (S) + Động từ (V) + Tân ngữ (O) + Trạng ngữ nơi chốn / thời gian.",
            "I drink a cup of coffee every morning.",
            "Tôi uống một tách cà phê vào mỗi buổi sáng."
        );
    }
}
