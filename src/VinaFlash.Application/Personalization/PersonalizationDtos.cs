using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Personalization;

public sealed record AdaptivePlacementQuestionDto(
    string QuestionId,
    CefrLevel DifficultyCefr,
    SkillType Skill,
    string Prompt,
    IReadOnlyList<string> Options,
    string CorrectAnswer,
    string ExplanationVi);

public sealed record AdaptivePlacementAnswerDto(
    string QuestionId,
    CefrLevel DifficultyCefr,
    SkillType Skill,
    bool IsCorrect);

public sealed record SubmitAdaptivePlacementRequest(
    IReadOnlyList<AdaptivePlacementAnswerDto> Answers,
    LearningGoalType? SelectedGoal = null);

public sealed record RadarSkillScoresDto(
    int Listening,
    int Speaking,
    int Reading,
    int Writing,
    int Vocabulary,
    int OverallScore,
    CefrLevel EstimatedCefr,
    string CefrLabelVi,
    string DisclaimerVi);

public sealed record AdaptivePlacementResultDto(
    RadarSkillScoresDto Proficiency,
    IReadOnlyList<string> RecommendedFocusAreas);

public sealed record UserLearningGoalDto(
    LearningGoalType GoalType,
    string GoalLabelVi,
    CefrLevel CurrentEstimatedCefr,
    CefrLevel TargetCefr,
    int DailyMinutesTarget,
    DateTime? LastPlacementTestAtUtc,
    IReadOnlyList<string> FocusTopics);

public sealed record UpdateLearningGoalRequest(
    LearningGoalType GoalType,
    CefrLevel TargetCefr,
    int DailyMinutesTarget);

public sealed record ProficiencyHistoryPointDto(
    DateTime RecordedAtUtc,
    int OverallScore,
    CefrLevel EstimatedCefr,
    string Source);

public sealed record WeakTopicRecommendationDto(
    SkillType Skill,
    string SkillLabelVi,
    string Topic,
    int UnresolvedMistakes,
    string SuggestedActionVi);

public sealed record LessonDecayReminderDto(
    Guid LessonId,
    string LessonTitle,
    int DaysSinceLastStudy,
    int RetentionEstimatePercent,
    string ReasonVi);

public sealed record PersonalizedDashboardDto(
    UserLearningGoalDto Goal,
    RadarSkillScoresDto CurrentRadar,
    IReadOnlyList<ProficiencyHistoryPointDto> History,
    IReadOnlyList<WeakTopicRecommendationDto> WeakTopics,
    IReadOnlyList<LessonDecayReminderDto> DecayReminders,
    string DisclaimerVi);

public interface IPersonalizationService
{
    Task<PersonalizedDashboardDto> GetDashboardAsync(Guid userId, CancellationToken ct = default);
    Task<UserLearningGoalDto> UpdateGoalAsync(Guid userId, UpdateLearningGoalRequest request, CancellationToken ct = default);
    IReadOnlyList<AdaptivePlacementQuestionDto> GetAdaptiveQuestionBank();
    Task<Result<AdaptivePlacementResultDto>> SubmitAdaptivePlacementAsync(
        Guid userId,
        SubmitAdaptivePlacementRequest request,
        CancellationToken ct = default);
}
