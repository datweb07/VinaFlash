using FluentAssertions;
using VinaFlash.Application.Speaking;
using VinaFlash.Application.Validators;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class PronunciationScorerTests
{
    [Fact]
    public void Score_ExactMatchIgnoringCaseAndPunctuation_ShouldReturn100Percent()
    {
        var result = PronunciationScorer.Score(
            "Hello! How are you today?",
            "hello how are you today");

        result.OverallScorePercent.Should().Be(100.0);
        result.IsPassed.Should().BeTrue();
        result.Words.Should().HaveCount(5);
        result.Words.Should().OnlyContain(w => w.Status == WordMatchStatus.Correct);
    }

    [Fact]
    public void Score_MissingOneMiddleWord_ShouldAlignRemainingWordsCorrectly()
    {
        var result = PronunciationScorer.Score(
            "I am a student",
            "I a student");

        result.Words.Should().HaveCount(4);
        result.Words[0].Status.Should().Be(WordMatchStatus.Correct); // I
        result.Words[1].Status.Should().Be(WordMatchStatus.Missing); // am
        result.Words[2].Status.Should().Be(WordMatchStatus.Correct); // a
        result.Words[3].Status.Should().Be(WordMatchStatus.Correct); // student
        result.OverallScorePercent.Should().Be(75.0);
        result.IsPassed.Should().BeTrue();
    }

    [Fact]
    public void Score_MinorPronunciationSlip_ShouldMarkWordAsAlmostCorrect()
    {
        var result = PronunciationScorer.Score(
            "Good morning teacher",
            "Good mornin teacher");

        result.Words.Should().HaveCount(3);
        result.Words[0].Status.Should().Be(WordMatchStatus.Correct);
        result.Words[1].Status.Should().Be(WordMatchStatus.AlmostCorrect);
        result.Words[2].Status.Should().Be(WordMatchStatus.Correct);
        result.IsPassed.Should().BeTrue();
    }

    [Fact]
    public void Score_EnglishContraction_ShouldMatchExpandedForm()
    {
        var result = PronunciationScorer.Score(
            "I am very happy",
            "I'm very happy");

        result.OverallScorePercent.Should().Be(100.0);
        result.IsPassed.Should().BeTrue();
    }

    [Fact]
    public void Score_AcceptedVariant_ShouldPickHighestScore()
    {
        var result = PronunciationScorer.Score(
            "Good afternoon",
            "Hello everyone",
            acceptedVariants: ["Hello everyone"]);

        result.OverallScorePercent.Should().Be(100.0);
        result.IsPassed.Should().BeTrue();
    }

    [Fact]
    public void Score_EmptyTranscript_ShouldReturnZeroAndAllMissing()
    {
        var result = PronunciationScorer.Score("Nice to meet you", "   ");

        result.OverallScorePercent.Should().Be(0);
        result.IsPassed.Should().BeFalse();
        result.Words.Should().HaveCount(4);
        result.Words.Should().OnlyContain(w => w.Status == WordMatchStatus.Missing);
    }

    [Theory]
    [InlineData("""{"targetSentence":"Nice to meet you!","phonetic":"/naɪs tuː miːt juː/","maxDurationSeconds":12,"passScoreThreshold":70}""", true)]
    [InlineData("""{"targetSentence":""}""", false)]
    [InlineData("""{"targetSentence":"Hello","maxDurationSeconds":1}""", false)]
    [InlineData("""{"targetSentence":"Hello","passScoreThreshold":15}""", false)]
    public void ExercisePayloadValidator_Speaking_ShouldValidateConstraints(string json, bool expectedValid)
    {
        var (isValid, _) = ExercisePayloadValidator.Validate(ExerciseType.Speaking, json);
        isValid.Should().Be(expectedValid);
    }

    [Fact]
    public void SpeakingFeatureSettings_DefaultShouldDisableCloudAndKeepZeroAudioRetention()
    {
        var defaults = SpeakingFeatureSettings.FromJsonOrDefault(null);
        defaults.CloudPronunciationEnabled.Should().BeFalse();
        defaults.AudioRetentionDays.Should().Be(0);
        defaults.MaxSkipSpeakingPerLesson.Should().Be(2);

        var custom = SpeakingFeatureSettings.FromJsonOrDefault("""{"cloudPronunciationEnabled":true,"cloudDailyLimitPerUser":15}""");
        custom.CloudPronunciationEnabled.Should().BeTrue();
        custom.CloudDailyLimitPerUser.Should().Be(15);
    }
}
