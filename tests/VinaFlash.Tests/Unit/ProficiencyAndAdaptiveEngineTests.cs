using FluentAssertions;
using VinaFlash.Application.Personalization;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class ProficiencyAndAdaptiveEngineTests
{
    [Fact]
    public void GetNextAdaptiveDifficulty_ShouldStepUpAfter2Correct_AndStepDownOnMistakes()
    {
        // A2 + 1 đúng -> giữ A2; 2 đúng liên tiếp -> lên B1
        ProficiencyAndAdaptiveEngine.GetNextAdaptiveDifficulty(CefrLevel.A2, true, 1, 0).Should().Be(CefrLevel.A2);
        ProficiencyAndAdaptiveEngine.GetNextAdaptiveDifficulty(CefrLevel.A2, true, 2, 0).Should().Be(CefrLevel.B1);

        // B2 + đúng tiếp -> không vượt quá B2
        ProficiencyAndAdaptiveEngine.GetNextAdaptiveDifficulty(CefrLevel.B2, true, 3, 0).Should().Be(CefrLevel.B2);

        // Sai ở B2 -> hạ ngay xuống B1
        ProficiencyAndAdaptiveEngine.GetNextAdaptiveDifficulty(CefrLevel.B2, false, 0, 1).Should().Be(CefrLevel.B1);

        // Sai 2 lần liên tiếp ở A2 -> hạ xuống A1
        ProficiencyAndAdaptiveEngine.GetNextAdaptiveDifficulty(CefrLevel.A2, false, 0, 2).Should().Be(CefrLevel.A1);
    }

    [Fact]
    public void EvaluateAdaptivePlacement_ShouldMapHighAndLowPerformanceToCefrWithDisclaimer()
    {
        var strongAnswers = new List<AdaptivePlacementAnswerDto>
        {
            new("pt_a2_1", CefrLevel.A2, SkillType.Reading, true),
            new("pt_b1_1", CefrLevel.B1, SkillType.Reading, true),
            new("pt_b2_1", CefrLevel.B2, SkillType.Reading, true),
            new("pt_b2_2", CefrLevel.B2, SkillType.Vocabulary, true),
            new("pt_b2_3", CefrLevel.B2, SkillType.Writing, true)
        };

        var strongResult = ProficiencyAndAdaptiveEngine.EvaluateAdaptivePlacement(strongAnswers);
        strongResult.EstimatedCefr.Should().Be(CefrLevel.B2);
        strongResult.OverallScore.Should().BeGreaterOrEqualTo(80);
        strongResult.DisclaimerVi.Should().Contain("không phải chứng chỉ");

        var beginnerAnswers = new List<AdaptivePlacementAnswerDto>
        {
            new("pt_a1_1", CefrLevel.A1, SkillType.Vocabulary, false),
            new("pt_a1_2", CefrLevel.A1, SkillType.Writing, false),
            new("pt_a1_3", CefrLevel.A1, SkillType.Listening, true)
        };

        var beginnerResult = ProficiencyAndAdaptiveEngine.EvaluateAdaptivePlacement(beginnerAnswers);
        beginnerResult.EstimatedCefr.Should().Be(CefrLevel.A1);
        beginnerResult.OverallScore.Should().BeLessThan(35);
    }

    [Fact]
    public void ComputeSkillProficiency_ShouldApplyBayesianSmoothingToPreventSingleQuestionInflation()
    {
        // Chỉ trả lời đúng 1/1 câu Listening -> KHÔNG được nhảy vọt lên 100
        var samples = new[]
        {
            new ProficiencyAndAdaptiveEngine.SkillPerformanceSample(SkillType.Listening, TotalItems: 1, CorrectItems: 1),
            new ProficiencyAndAdaptiveEngine.SkillPerformanceSample(SkillType.Vocabulary, TotalItems: 20, CorrectItems: 18)
        };

        var radar = ProficiencyAndAdaptiveEngine.ComputeSkillProficiency(samples, baselineScore: 30);
        radar.Listening.Should().BeLessThan(60);
        radar.Vocabulary.Should().BeGreaterThan(radar.Listening);
        radar.DisclaimerVi.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void DetectDecayingLessons_ShouldFlagOldLessonsAndIgnoreFreshLessons()
    {
        var now = new DateTime(2026, 12, 24, 8, 0, 0, DateTimeKind.Utc);
        var items = new[]
        {
            new ProficiencyAndAdaptiveEngine.CompletedLessonHistoryItem(Guid.NewGuid(), "Bài mới học hôm qua", now.AddDays(-1), PassedCount: 1),
            new ProficiencyAndAdaptiveEngine.CompletedLessonHistoryItem(Guid.NewGuid(), "Bài học 8 ngày trước", now.AddDays(-8), PassedCount: 1)
        };

        var reminders = ProficiencyAndAdaptiveEngine.DetectDecayingLessons(items, now);
        reminders.Should().ContainSingle();
        reminders[0].LessonTitle.Should().Be("Bài học 8 ngày trước");
        reminders[0].RetentionEstimatePercent.Should().BeLessThan(65);
    }
}
