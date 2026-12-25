using VinaFlash.Application.DTOs;

namespace VinaFlash.Application.Services;

public enum RoadNodeKind { Unit, Lesson, Review, Chest }

/// <summary>Một hàng trên lộ trình. <see cref="Offset"/> là độ lệch ngang (dp) của nút.</summary>
public sealed record RoadNode(
    RoadNodeKind Kind,
    int UnitNumber,
    string UnitTitle,
    string? UnitDescription,
    Guid? LessonId,
    string Title,
    int Index,
    int Count,
    int XpReward,
    bool IsCompleted,
    bool IsUnlocked,
    bool IsCurrent,
    double Offset,
    string? LockedHint,
    Guid UnitId = default,
    bool IsSkipped = false);

/// <summary>Trải khóa học thành một dòng chảy liên tục: tiêu đề chương, các bài, bài ôn chương, rương.</summary>
public static class RoadmapBuilder
{
    public const double Amplitude = 60;

    public static IReadOnlyList<RoadNode> Build(CourseDetailDto course)
    {
        var nodes = new List<RoadNode>();
        var currentId = course.Units.SelectMany(u => u.Lessons).FirstOrDefault(l => l is { IsUnlocked: true, IsCompleted: false, IsSkipped: false })?.Id;
        string? previousTitle = null;
        int step = 0;
        int unitNumber = 0;

        foreach (var unit in course.Units)
        {
            unitNumber++;
            int count = unit.Lessons.Count;
            bool unitDone = count > 0 && unit.Lessons.All(l => l.IsCompleted);

            RoadNode Node(RoadNodeKind kind) => new(
                kind, unitNumber, unit.Title, unit.Description, null, unit.Title, 0, count, 0,
                unitDone, unitDone, false, 0, unitDone ? null : $"Học xong chương {unitNumber} để mở nhé", unit.Id);

            nodes.Add(Node(RoadNodeKind.Unit));

            for (int i = 0; i < count; i++)
            {
                var lesson = unit.Lessons[i];
                nodes.Add(new RoadNode(
                    RoadNodeKind.Lesson, unitNumber, unit.Title, unit.Description, lesson.Id, lesson.Title,
                    i + 1, count, lesson.XpReward,
                    lesson.IsCompleted, lesson.IsUnlocked, lesson.Id == currentId,
                    OffsetAt(step++),
                    lesson.IsUnlocked || previousTitle is null ? null : $"Học xong bài “{previousTitle}” để mở nhé", unit.Id, lesson.IsSkipped));
                previousTitle = lesson.Title;
            }

            if (count > 0)
            {
                nodes.Add(Node(RoadNodeKind.Review) with { Title = "Ôn chương", Offset = OffsetAt(step++) });
                nodes.Add(Node(RoadNodeKind.Chest) with { Title = "Rương chương", Offset = OffsetAt(step++) });
            }
        }

        return nodes;
    }

    public static double OffsetAt(int step) => Math.Round(Amplitude * Math.Sin(step * Math.PI / 4), 1);

    /// <summary>Bỏ tiền tố "Chương N:" để không lặp với nhãn chương.</summary>
    public static string ShortTitle(string unitTitle)
    {
        int colon = unitTitle.IndexOf(':');
        return colon > 0 && unitTitle.StartsWith("Chương", StringComparison.OrdinalIgnoreCase)
            ? unitTitle[(colon + 1)..].Trim()
            : unitTitle;
    }
}
