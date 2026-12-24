using VinaFlash.Application.Services;
using Xunit;

namespace VinaFlash.Tests;

public class NavigationAndFirstRunTests
{
    [Theory]
    [InlineData(false, false, 0, true)]   // người mới
    [InlineData(true, false, 0, false)]   // đã xem rồi
    [InlineData(false, true, 0, false)]   // người dùng bản cũ đã đăng nhập
    [InlineData(false, false, 30, false)] // khách dùng bản cũ đã có XP
    public void Onboarding_OnlyForNewUsers(bool completed, bool signedIn, int xp, bool expected) =>
        Assert.Equal(expected, FirstRunPolicy.ShouldShowOnboarding(completed, signedIn, xp));

    [Fact]
    public void AccountPrompt_WaitsForFirstLesson()
    {
        Assert.False(FirstRunPolicy.ShouldShowAfterFirstLesson(pending: true, totalXp: 0));
        Assert.True(FirstRunPolicy.ShouldShowAfterFirstLesson(pending: true, totalXp: 10));
        Assert.False(FirstRunPolicy.ShouldShowAfterFirstLesson(pending: false, totalXp: 10));
    }

    [Theory]
    [InlineData("leaderboard", "//league")]
    [InlineData("trophy-quests", "//quests")]
    [InlineData("feed", "//social")]
    public void LegacyRoutes_PointToNewTabs(string legacy, string target) =>
        Assert.Equal(target, AppRoutes.Legacy[legacy]);
}
