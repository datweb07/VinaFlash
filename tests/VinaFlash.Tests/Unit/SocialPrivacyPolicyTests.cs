using FluentAssertions;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class SocialPrivacyPolicyTests
{
    private readonly Guid _viewer = Guid.NewGuid();
    private readonly Guid _target = Guid.NewGuid();

    [Theory]
    [InlineData(ProfileVisibility.Private, false, false, false)]
    [InlineData(ProfileVisibility.Private, false, true, false)]
    [InlineData(ProfileVisibility.FriendsOnly, false, false, false)]
    [InlineData(ProfileVisibility.FriendsOnly, false, true, true)]
    [InlineData(ProfileVisibility.Public, false, false, true)]
    [InlineData(ProfileVisibility.Public, true, true, false)] // Bị chặn -> ẩn hoàn toàn dù Public & từng là bạn
    public void CanViewProfile_ShouldEnforcePrivacyAndBlockRules(
        ProfileVisibility visibility,
        bool isBlocked,
        bool isFriend,
        bool expected)
    {
        bool actual = SocialPrivacyPolicy.CanViewProfile(_viewer, _target, visibility, isBlocked, isFriend);
        actual.Should().Be(expected);
    }

    [Fact]
    public void CanViewProfile_SelfView_ShouldAlwaysBeAllowedUnlessBlocked()
    {
        SocialPrivacyPolicy.CanViewProfile(_viewer, _viewer, ProfileVisibility.Private, isBlockedEitherWay: false, isFriend: false)
            .Should().BeTrue();
    }

    [Fact]
    public void NormalizePair_ShouldReturnIdenticalOrderedTupleRegardlessOfArgumentOrder()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        var pair1 = SocialPrivacyPolicy.NormalizePair(a, b);
        var pair2 = SocialPrivacyPolicy.NormalizePair(b, a);

        pair1.Should().Be(pair2);
        pair1.UserAId.CompareTo(pair1.UserBId).Should().BeLessThan(0);
    }

    [Theory]
    [InlineData("user@gmail.com", true)]
    [InlineData("test@vinaflash.vn", true)]
    [InlineData("minh_anh_99", false)]
    [InlineData("VF7K-9M2P", false)]
    public void IsLikelyEmailQuery_ShouldBlockEmailEnumeration(string query, bool expectedBlocked)
    {
        SocialPrivacyPolicy.IsLikelyEmailQuery(query).Should().Be(expectedBlocked);
    }
}
