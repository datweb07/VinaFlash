using FluentAssertions;
using VinaFlash.Application.Exercises;

namespace VinaFlash.Tests.Unit;

public sealed class AnswerGradingServiceTests
{
    private readonly AnswerGradingService _sut = new();

    [Theory]
    [InlineData("Hello, world!", "hello world")]
    [InlineData("  Xin   chào!  ", "xin chào")]
    [InlineData("I'm fine, thank you.", "i m fine thank you")]
    public void Normalize_ShouldStripPunctuationAndCollapseSpaces(string input, string expected)
    {
        _sut.Normalize(input).Should().Be(expected);
    }

    [Fact]
    public void GradeTextAnswer_ExactMatchIgnoringCaseAndPunctuation_ShouldBeCorrect()
    {
        var result = _sut.GradeTextAnswer("  GOOD MORNING! ", ["Good morning", "Chào buổi sáng"]);

        result.Status.Should().Be(AnswerGradeStatus.Correct);
        result.IsAccepted.Should().BeTrue();
        result.EditDistance.Should().Be(0);
    }

    [Fact]
    public void GradeTextAnswer_SecondAcceptedAnswer_ShouldBeCorrect()
    {
        var result = _sut.GradeTextAnswer("Tôi là sinh viên", ["Mình là sinh viên", "Tôi là sinh viên"]);

        result.Status.Should().Be(AnswerGradeStatus.Correct);
        result.CanonicalAnswer.Should().Be("Tôi là sinh viên");
    }

    [Fact]
    public void GradeTextAnswer_MinorTypoOnLongWord_ShouldBeAlmostCorrectWithWarning()
    {
        var result = _sut.GradeTextAnswer("Good mornnig", ["Good morning"]);

        result.Status.Should().Be(AnswerGradeStatus.AlmostCorrect);
        result.IsAccepted.Should().BeTrue();
        result.CanonicalAnswer.Should().Be("Good morning");
        result.FeedbackMessage.Should().Contain("Gần đúng");
    }

    [Fact]
    public void GradeTextAnswer_MinorTypoOnVeryShortWord_ShouldBeIncorrect()
    {
        var result = _sut.GradeTextAnswer("cat", ["car"]);

        result.Status.Should().Be(AnswerGradeStatus.Incorrect);
        result.IsAccepted.Should().BeFalse();
    }

    [Fact]
    public void GradeTextAnswer_EmptyInput_ShouldBeIncorrect()
    {
        var result = _sut.GradeTextAnswer("   ", ["Hello"]);

        result.Status.Should().Be(AnswerGradeStatus.Incorrect);
        result.IsAccepted.Should().BeFalse();
    }

    [Fact]
    public void GradeWordOrder_CorrectSequence_ShouldBeCorrect()
    {
        var result = _sut.GradeWordOrder(["I", "love", "coffee"], ["I", "love", "coffee"]);
        result.Status.Should().Be(AnswerGradeStatus.Correct);
    }

    [Fact]
    public void GradeWordOrder_WrongSequence_ShouldBeIncorrect()
    {
        var result = _sut.GradeWordOrder(["coffee", "love", "I"], ["I", "love", "coffee"]);
        result.Status.Should().Be(AnswerGradeStatus.Incorrect);
    }

    [Fact]
    public void GradeMatchPairs_AllMatched_ShouldBeCorrect()
    {
        var expected = new[]
        {
            new MatchPairItem("apple", "quả táo"),
            new MatchPairItem("water", "nước")
        };
        var user = new Dictionary<string, string>
        {
            ["apple"] = "Quả táo",
            ["water"] = "nước"
        };

        var result = _sut.GradeMatchPairs(user, expected);
        result.Status.Should().Be(AnswerGradeStatus.Correct);
    }
}
