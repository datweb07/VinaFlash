using VinaFlash.Application.DTOs;
using VinaFlash.Application.Services;
using Xunit;

namespace VinaFlash.Tests;

public class RoadmapTests
{
    private static LessonSummaryDto Lesson(Guid unit, string title, bool done, bool open) =>
        new(Guid.NewGuid(), unit, title, null, 0, 10, 4, done, open, 0, DateTime.UtcNow);

    [Fact]
    public void Build_IsOneStream_WithReviewAndChestPerChapter()
    {
        var u1 = Guid.NewGuid();
        var u2 = Guid.NewGuid();
        var course = new CourseDetailDto(Guid.NewGuid(), "c", "Khóa", null, "A1", 0, null,
        [
            new UnitDto(u1, Guid.Empty, "Chào hỏi", null, 0, [Lesson(u1, "A", true, true), Lesson(u1, "B", false, true)], DateTime.UtcNow),
            new UnitDto(u2, Guid.Empty, "Gia đình", null, 1, [Lesson(u2, "C", false, false)], DateTime.UtcNow)
        ], DateTime.UtcNow);

        var nodes = RoadmapBuilder.Build(course);

        Assert.Equal(
            new[] { RoadNodeKind.Unit, RoadNodeKind.Lesson, RoadNodeKind.Lesson, RoadNodeKind.Review, RoadNodeKind.Chest,
                    RoadNodeKind.Unit, RoadNodeKind.Lesson, RoadNodeKind.Review, RoadNodeKind.Chest },
            nodes.Select(n => n.Kind));
        Assert.Equal("B", Assert.Single(nodes, n => n.IsCurrent).Title);
        Assert.Contains("“B”", nodes[6].LockedHint);
        Assert.False(nodes[3].IsUnlocked);
        Assert.All(nodes, n => Assert.InRange(n.Offset, -RoadmapBuilder.Amplitude, RoadmapBuilder.Amplitude));
    }

    [Fact]
    public void ShortTitle_DropsTheRepeatedChapterPrefix()
    {
        Assert.Equal("Giao tiếp hằng ngày", RoadmapBuilder.ShortTitle("Chương 1: Giao tiếp hằng ngày"));
        Assert.Equal("Gia đình", RoadmapBuilder.ShortTitle("Gia đình"));
    }

    [Fact]
    public void WordOfDay_IsStableForADay_AndChangesNextDay()
    {
        string[] words = ["cat", "Apple", "apple", "dog"];
        var day = new DateOnly(2026, 12, 24);
        var today = WordOfDay.Pick(words, w => w, day);
        Assert.Equal(today, WordOfDay.Pick(words.Reverse(), w => w, day));
        Assert.NotEqual(today, WordOfDay.Pick(words, w => w, day.AddDays(1)));
    }

    [Fact]
    public void Home_IsRefreshedOnlyAfterFiveMinutes()
    {
        var now = DateTime.UtcNow;
        Assert.True(HomeRefreshPolicy.IsStale(null, now));
        Assert.False(HomeRefreshPolicy.IsStale(now.AddMinutes(-4), now));
        Assert.True(HomeRefreshPolicy.IsStale(now.AddMinutes(-6), now));
    }
}
