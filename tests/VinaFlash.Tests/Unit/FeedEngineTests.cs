using FluentAssertions;
using VinaFlash.Application.Feed;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class FeedEngineTests
{
    [Fact]
    public void RenderMessage_ShouldProduceVietnameseTemplatesForAllEventTypes()
    {
        var (badge, _) = FeedTemplateAndCursorEngine.RenderMessage(
            "Minh Anh", ActivityEventType.BadgeUnlocked, """{"title":"Người Khởi Đầu"}""");
        badge.Should().Be("""Minh Anh vừa nhận huy hiệu "Người Khởi Đầu"!""");

        var (medal, _) = FeedTemplateAndCursorEngine.RenderMessage(
            "Minh Anh", ActivityEventType.MedalTierUp, """{"title":"Chiến Binh Streak","tier":"Gold"}""");
        medal.Should().Contain("bậc Vàng").And.Contain("Chiến Binh Streak");

        var (streak, _) = FeedTemplateAndCursorEngine.RenderMessage(
            "Nam", ActivityEventType.StreakMilestone, """{"streakDays":30}""");
        streak.Should().Contain("30 ngày liên tiếp");

        var (unit, _) = FeedTemplateAndCursorEngine.RenderMessage(
            "Lan", ActivityEventType.UnitCompleted, """{"unitTitle":"Chương 2: Giao tiếp cơ bản"}""");
        unit.Should().Contain("Chương 2: Giao tiếp cơ bản");

        var (league, _) = FeedTemplateAndCursorEngine.RenderMessage(
            "Huy", ActivityEventType.LeaguePromoted, """{"leagueName":"Vàng"}""");
        league.Should().Contain("hạng Vàng");

        var (quest, _) = FeedTemplateAndCursorEngine.RenderMessage(
            "Hà", ActivityEventType.QuestCompleted, """{"title":"Hoàn thành 3 bài học"}""");
        quest.Should().Contain("Hoàn thành 3 bài học");
    }

    [Fact]
    public void RenderMessage_ShouldFormatAggregatedCountWhenFolded()
    {
        var (headline, detail) = FeedTemplateAndCursorEngine.RenderMessage(
            "Minh Anh", ActivityEventType.QuestCompleted, """{"title":"Học 20 phút"}""", aggregatedCount: 3);

        headline.Should().Contain("3 nhiệm vụ");
        detail.Should().Contain("Học 20 phút");
    }

    [Fact]
    public void FoldConsecutiveEvents_ShouldMergeSameActorRepeatableEventsWithin6Hours()
    {
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var t0 = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

        var raw = new List<FeedTemplateAndCursorEngine.RawFeedCandidate>
        {
            new(Guid.NewGuid(), userA, ActivityEventType.QuestCompleted, """{"title":"Q3"}""", t0),
            new(Guid.NewGuid(), userA, ActivityEventType.QuestCompleted, """{"title":"Q2"}""", t0.AddMinutes(-30)),
            new(Guid.NewGuid(), userA, ActivityEventType.QuestCompleted, """{"title":"Q1"}""", t0.AddHours(-2)),
            // Khác user -> không gộp
            new(Guid.NewGuid(), userB, ActivityEventType.QuestCompleted, """{"title":"QB"}""", t0.AddHours(-2).AddMinutes(-5)),
            // Cùng userA nhưng cách hơn 6 giờ -> không gộp
            new(Guid.NewGuid(), userA, ActivityEventType.QuestCompleted, """{"title":"QOld"}""", t0.AddHours(-10))
        };

        var folded = FeedTemplateAndCursorEngine.FoldConsecutiveEvents(raw);

        folded.Should().HaveCount(3);
        folded[0].AggregatedCount.Should().Be(3);
        folded[0].Primary.EventId.Should().Be(raw[0].EventId);
        folded[1].AggregatedCount.Should().Be(1);
        folded[1].Primary.ActorUserId.Should().Be(userB);
        folded[2].AggregatedCount.Should().Be(1);
    }

    [Fact]
    public void CursorCodec_ShouldRoundTripAndRejectMalformedInput()
    {
        var time = new DateTime(2026, 12, 23, 8, 30, 15, DateTimeKind.Utc);
        var id = Guid.NewGuid();

        string cursor = FeedTemplateAndCursorEngine.EncodeCursor(time, id);
        cursor.Should().NotBeNullOrWhiteSpace();
        cursor.Should().NotContain("+").And.NotContain("/").And.NotContain("=");

        bool ok = FeedTemplateAndCursorEngine.TryDecodeCursor(cursor, out var decodedTime, out var decodedId);
        ok.Should().BeTrue();
        decodedTime.Should().Be(time);
        decodedId.Should().Be(id);

        FeedTemplateAndCursorEngine.TryDecodeCursor("not-valid-base64!!!", out _, out _).Should().BeFalse();
        FeedTemplateAndCursorEngine.TryDecodeCursor(null, out _, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(ProfileVisibility.Public, true, false, false, true)]
    [InlineData(ProfileVisibility.Public, false, true, false, false)] // Actor tắt ShowActivityOnFeed
    [InlineData(ProfileVisibility.Public, true, true, true, false)]   // Bị chặn -> ẩn tuyệt đối
    [InlineData(ProfileVisibility.FriendsOnly, true, true, false, true)]
    [InlineData(ProfileVisibility.FriendsOnly, true, false, false, false)]
    [InlineData(ProfileVisibility.Private, true, true, false, false)]
    public void CanViewFeedEvent_ShouldEnforcePrivacyAndBlockRules(
        ProfileVisibility visibility,
        bool actorAllowsFeed,
        bool isFriend,
        bool isBlocked,
        bool expected)
    {
        var viewer = Guid.NewGuid();
        var actor = Guid.NewGuid();

        FeedTemplateAndCursorEngine.CanViewFeedEvent(viewer, actor, visibility, actorAllowsFeed, isFriend, isBlocked)
            .Should().Be(expected);
    }
}
