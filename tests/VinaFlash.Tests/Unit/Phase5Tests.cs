using FluentAssertions;
using VinaFlash.Application.Feed;
using VinaFlash.Application.Quests;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using Xunit;

namespace VinaFlash.Tests.Unit;

public sealed class Phase5Tests
{
    private static List<QuestDefinition> Pool() =>
        new[]
        {
            AchievementRuleType.TotalXp, AchievementRuleType.LessonsCompleted,
            AchievementRuleType.PracticeSessionsCompleted, AchievementRuleType.CardsReviewed,
            AchievementRuleType.PerfectLessons, AchievementRuleType.SpeakingExercisesCompleted
        }
        .SelectMany((rule, i) => new[] { 1, 2 }.Select(n => new QuestDefinition
        {
            Code = $"{rule}_{n}", Period = QuestPeriod.Daily, RuleType = rule, TargetValue = n, SortOrder = i * 2 + n
        }))
        .ToList();

    [Fact]
    public void DailyQuests_AreThreeDifferentKinds_StableForTheDay_AndVaryBetweenDays()
    {
        var user = Guid.NewGuid();
        var start = new DateOnly(2026, 12, 1);

        var first = DailyQuestSelector.Pick(user, start, Pool());
        first.Should().HaveCount(3);
        first.Select(q => q.RuleType).Should().OnlyHaveUniqueItems();
        DailyQuestSelector.Pick(user, start, Pool()).Select(q => q.Code).Should().Equal(first.Select(q => q.Code));

        Enumerable.Range(0, 14)
            .Select(i => string.Join(",", DailyQuestSelector.Pick(user, start.AddDays(i), Pool()).Select(q => q.Code)))
            .Distinct().Count().Should().BeGreaterThan(5);
    }

    [Fact]
    public void Feed_MergesDifferentPeopleReachingTheSameLeague()
    {
        var now = new DateTime(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc);
        FeedTemplateAndCursorEngine.RawFeedCandidate Promoted(Guid who, string league, int minutesAgo) =>
            new(Guid.NewGuid(), who, ActivityEventType.LeaguePromoted, $$"""{"leagueName":"{{league}}"}""", now.AddMinutes(-minutesAgo));

        var folded = FeedTemplateAndCursorEngine.FoldConsecutiveEvents(
        [
            Promoted(Guid.NewGuid(), "Bạc", 0),
            Promoted(Guid.NewGuid(), "Bạc", 5),
            Promoted(Guid.NewGuid(), "Bạc", 9),
            Promoted(Guid.NewGuid(), "Vàng", 12)
        ]);

        folded.Should().HaveCount(2);
        folded[0].AggregatedCount.Should().Be(3);
        folded[0].OtherActors.Should().Be(2);
        FeedTemplateAndCursorEngine.RenderMessage("Lan", ActivityEventType.LeaguePromoted, """{"leagueName":"Bạc"}""", 3, 2)
            .Headline.Should().StartWith("Lan và 2 người khác đã lên hạng Bạc");
    }
}
