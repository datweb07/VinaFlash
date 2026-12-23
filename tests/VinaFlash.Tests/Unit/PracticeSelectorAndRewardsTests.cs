using FluentAssertions;
using VinaFlash.Application.Practice;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class PracticeSelectorAndRewardsTests
{
    private static TaggedExerciseCandidate MakeCandidate(
        SkillType skill,
        string topic = "Chào hỏi",
        CefrLevel cefr = CefrLevel.A1,
        bool isMistake = false,
        int wrongCount = 0,
        bool isDueVocab = false) => new(
            ExerciseId: Guid.NewGuid(),
            Type: ExerciseType.MultipleChoice,
            Prompt: $"Câu hỏi {skill} - {topic}",
            Explanation: null,
            PayloadJson: """{"options":["A","B"],"correctIndex":0}""",
            Skill: skill,
            CefrLevel: cefr,
            Topic: topic,
            GrammarTip: skill == SkillType.Grammar ? new GrammarTipDto("Thì hiện tại đơn", "Dùng cho thói quen", "I work every day.", "Tôi làm việc mỗi ngày.") : null,
            IsUnresolvedMistake: isMistake,
            MistakeWrongCount: wrongCount,
            MistakeConsecutiveCorrect: 0,
            IsDueVocabularyRelated: isDueVocab);

    [Fact]
    public void AnalyzeSkillStrengths_ShouldRankSkillWithLowAccuracyAndMistakesAsWeakest()
    {
        var samples = new[]
        {
            new SkillHistorySample(SkillType.Vocabulary, TotalAnswered: 20, CorrectAnswered: 19, UnresolvedMistakes: 0), // 95%
            new SkillHistorySample(SkillType.Grammar, TotalAnswered: 10, CorrectAnswered: 5, UnresolvedMistakes: 3),     // 50 - 24 = 26%
            new SkillHistorySample(SkillType.Listening, TotalAnswered: 10, CorrectAnswered: 8, UnresolvedMistakes: 1)    // 80 - 8 = 72%
        };

        var strengths = PracticeSessionSelector.AnalyzeSkillStrengths(samples);

        strengths[0].Skill.Should().Be(SkillType.Grammar);
        strengths[0].StrengthPercent.Should().Be(26.0);
        strengths[0].IsWeak.Should().BeTrue();

        strengths.Single(s => s.Skill == SkillType.Vocabulary).IsWeak.Should().BeFalse();
    }

    [Fact]
    public void SelectQuestions_SmartDaily_ShouldPrioritizeMistakesWeakSkillsAndDueVocab()
    {
        var mistake1 = MakeCandidate(SkillType.Grammar, isMistake: true, wrongCount: 4);
        var mistake2 = MakeCandidate(SkillType.Listening, isMistake: true, wrongCount: 2);
        var dueVocab1 = MakeCandidate(SkillType.Vocabulary, isDueVocab: true);
        var dueVocab2 = MakeCandidate(SkillType.Vocabulary, isDueVocab: true);
        var filler1 = MakeCandidate(SkillType.Reading);
        var filler2 = MakeCandidate(SkillType.Writing);

        var pool = new[] { filler1, filler2, dueVocab1, dueVocab2, mistake1, mistake2 };
        var selected = PracticeSessionSelector.SelectQuestions(
            pool,
            new PracticeSessionRequest(PracticeMode.SmartDaily, DurationMinutes: 5));

        selected.Should().HaveCount(5);
        selected.Select(x => x.ExerciseId).Should().Contain(mistake1.ExerciseId);
        selected.Select(x => x.ExerciseId).Should().Contain(mistake2.ExerciseId);
        selected.Select(x => x.ExerciseId).Should().Contain(dueVocab1.ExerciseId);
    }

    [Fact]
    public void SelectQuestions_BySkillAndTopic_ShouldFilterStrictly()
    {
        var pool = new[]
        {
            MakeCandidate(SkillType.Grammar, topic: "Thì hiện tại", cefr: CefrLevel.A1),
            MakeCandidate(SkillType.Grammar, topic: "Thì quá khứ", cefr: CefrLevel.A2),
            MakeCandidate(SkillType.Vocabulary, topic: "Thì hiện tại", cefr: CefrLevel.A1)
        };

        var selected = PracticeSessionSelector.SelectQuestions(
            pool,
            new PracticeSessionRequest(PracticeMode.BySkillAndTopic, Skill: SkillType.Grammar, CefrLevel: CefrLevel.A1, Topic: "Thì hiện tại", DurationMinutes: 10));

        selected.Should().HaveCount(1);
        selected[0].Skill.Should().Be(SkillType.Grammar);
        selected[0].GrammarTip.Should().NotBeNull();
    }

    [Fact]
    public void UserMistake_ShouldResolveOnlyAfterThreeConsecutiveCorrectAnswers()
    {
        var mistake = new UserMistake
        {
            UserId = Guid.NewGuid(),
            ExerciseId = Guid.NewGuid(),
            Skill = SkillType.Grammar,
            Topic = "Thì hiện tại",
            WrongCount = 1
        };

        var t0 = DateTime.UtcNow;
        mistake.RecordCorrect(t0);
        mistake.RecordCorrect(t0.AddMinutes(1));
        mistake.IsResolved.Should().BeFalse();
        mistake.ConsecutiveCorrectCount.Should().Be(2);

        // Làm sai 1 lần -> reset chuỗi đúng về 0
        mistake.RecordWrong(t0.AddMinutes(2));
        mistake.ConsecutiveCorrectCount.Should().Be(0);
        mistake.WrongCount.Should().Be(2);
        mistake.IsResolved.Should().BeFalse();

        // Đúng đủ 3 lần liên tiếp -> giải quyết xong khỏi Sổ lỗi sai
        mistake.RecordCorrect(t0.AddMinutes(3));
        mistake.RecordCorrect(t0.AddMinutes(4));
        mistake.RecordCorrect(t0.AddMinutes(5));
        mistake.IsResolved.Should().BeTrue();
        mistake.ConsecutiveCorrectCount.Should().Be(3);
    }

    [Fact]
    public void PracticeRewardCalculator_ShouldAwardLowerRewardsThanRoadmapAndRespectDailyCap()
    {
        // Phiên 5 phút đúng 100% -> 8 XP, 4 Xu (thấp hơn bài lộ trình 24 XP / 15 Xu)
        var r1 = PracticeRewardCalculator.Calculate(5, totalQuestions: 5, correctCount: 5, 0, 0);
        r1.XpAwarded.Should().Be(8);
        r1.CoinsAwarded.Should().Be(4);
        r1.HitDailyPracticeCap.Should().BeFalse();

        // Đã kiếm 26 XP & 18 Xu từ luyện tập hôm nay -> bị kẹp trần 30 XP / 20 Xu
        var r2 = PracticeRewardCalculator.Calculate(15, totalQuestions: 15, correctCount: 15, 26, 18);
        r2.XpAwarded.Should().Be(4);
        r2.CoinsAwarded.Should().Be(2);
        r2.HitDailyPracticeCap.Should().BeTrue();

        // Dưới 50% độ chính xác -> 0 thưởng
        var r3 = PracticeRewardCalculator.Calculate(10, totalQuestions: 10, correctCount: 4, 0, 0);
        r3.XpAwarded.Should().Be(0);
        r3.CoinsAwarded.Should().Be(0);
    }
}
