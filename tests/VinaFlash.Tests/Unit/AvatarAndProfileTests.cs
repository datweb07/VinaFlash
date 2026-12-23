using FluentAssertions;
using VinaFlash.Application.Avatar;

namespace VinaFlash.Tests.Unit;

public sealed class AvatarAndProfileTests
{
    [Theory]
    [InlineData("Minh Anh", true)]
    [InlineData("Nguyễn Hoàng Nam", true)]
    [InlineData("Admin VinaFlash", false)]
    [InlineData("System Official", false)]
    [InlineData("Địt mẹ", false)]
    [InlineData("A", false)]
    public void IsCleanDisplayName_ShouldFilterProfanityAndImpersonation(string name, bool expectedValid)
    {
        bool actual = ProfileContentFilter.IsCleanDisplayName(name, out _);
        actual.Should().Be(expectedValid);
    }

    [Theory]
    [InlineData("minh_anh_99", true)]
    [InlineData("hocvien2026", true)]
    [InlineData("ab", false)]
    [InlineData("Minh Anh!", false)]
    [InlineData("admin_01", false)]
    public void IsValidUsername_ShouldEnforceFormatAndSafety(string username, bool expectedValid)
    {
        bool actual = ProfileContentFilter.IsValidUsername(username, out _);
        actual.Should().Be(expectedValid);
    }

    [Fact]
    public void GenerateFriendCode_ShouldProduceReadable8CharHyphenatedCode()
    {
        var code = ProfileContentFilter.GenerateFriendCode();

        code.Should().MatchRegex(@"^[A-Z2-9]{4}-[A-Z2-9]{4}$");
        code.Should().NotContainAny("0", "O", "1", "I", "L");
    }

    [Fact]
    public void UpdateProfileCustomizationValidator_ShouldEnforceMaxThreeUniqueShowcasedBadges()
    {
        var validator = new UpdateProfileCustomizationRequestValidator();

        var tooMany = validator.Validate(new UpdateProfileCustomizationRequest(
            "Minh Anh",
            "minh_anh",
            null,
            [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()]));
        tooMany.IsValid.Should().BeFalse();

        var duplicateId = Guid.NewGuid();
        var duplicate = validator.Validate(new UpdateProfileCustomizationRequest(
            "Minh Anh",
            "minh_anh",
            null,
            [duplicateId, duplicateId]));
        duplicate.IsValid.Should().BeFalse();

        var valid = validator.Validate(new UpdateProfileCustomizationRequest(
            "Minh Anh",
            "minh_anh",
            "title_starter",
            [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()]));
        valid.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, "A0")]
    [InlineData(120, "A1")]
    [InlineData(600, "A2")]
    [InlineData(1800, "B1")]
    [InlineData(3500, "B2")]
    public void EstimateCefrBand_ShouldMapXpToExpectedBand(int xp, string expectedPrefix)
    {
        ProfileContentFilter.EstimateCefrBand(xp).Should().StartWith(expectedPrefix);
    }
}
