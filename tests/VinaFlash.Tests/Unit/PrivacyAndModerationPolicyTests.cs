using FluentAssertions;
using VinaFlash.Application.Compliance;

namespace VinaFlash.Tests.Unit;

public sealed class PrivacyAndModerationPolicyTests
{
    [Theory]
    [InlineData(2015, true)]   // 11 tuổi -> dưới 16
    [InlineData(2011, true)]   // 15 tuổi -> dưới 16
    [InlineData(2010, false)]  // 16 tuổi -> đủ 16
    [InlineData(2000, false)]
    [InlineData(null, false)]
    public void EvaluateIsUnder16_ShouldClassifyCorrectly(int? birthYear, bool expectedUnder16)
    {
        var today = new DateOnly(2026, 12, 24);
        PrivacyAndModerationPolicy.EvaluateIsUnder16(birthYear, today).Should().Be(expectedUnder16);
    }

    [Theory]
    [InlineData("Admin VinaFlash", false, "IMPERSONATION_BLOCKED")]
    [InlineData("CSKH Hỗ Trợ", false, "IMPERSONATION_BLOCKED")]
    [InlineData("the_4dm1n_pro", true, "IMPERSONATION_BLOCKED")]
    [InlineData("4dm1n Pro", false, "IMPERSONATION_BLOCKED")]
    [InlineData("v1nafl4sh_mod", true, "IMPERSONATION_BLOCKED")]
    [InlineData("quan_tri_vien", true, "IMPERSONATION_BLOCKED")]
    [InlineData("Con Chó Đẻ", false, "PROFANITY_BLOCKED")]
    [InlineData("f_u_c_k_you", true, "PROFANITY_BLOCKED")]
    [InlineData("superfuck99", true, "PROFANITY_BLOCKED")]
    public void ValidateDisplayNameOrUsername_ShouldBlockImpersonationAndProfanity(
        string input, bool isUsername, string expectedCode)
    {
        var result = PrivacyAndModerationPolicy.ValidateDisplayNameOrUsername(input, isUsername);

        result.IsAllowed.Should().BeFalse();
        result.ErrorCode.Should().Be(expectedCode);
    }

    [Theory]
    [InlineData("Minh Anh", false)]
    [InlineData("Nguyễn Thành Đạt", false)]
    [InlineData("minh_anh_2026", true)]
    [InlineData("english_learner", true)]
    public void ValidateDisplayNameOrUsername_ShouldAllowCleanVietnameseAndEnglishNames(string input, bool isUsername)
    {
        var result = PrivacyAndModerationPolicy.ValidateDisplayNameOrUsername(input, isUsername);
        result.IsAllowed.Should().BeTrue();
    }

    [Fact]
    public void GetPolicyDocument_ShouldIncludeRequiredSectionsAndMonetizationStatus()
    {
        var doc = PrivacyAndModerationPolicy.GetPolicyDocument();

        doc.Version.Should().Be(PrivacyAndModerationPolicy.CurrentPolicyVersion);
        doc.MonetizationNote.Should().Contain("không tự gia hạn").And.Contain("Không quảng cáo");
        doc.Sections.Should().HaveCountGreaterThanOrEqualTo(5);
    }
}
