using FluentValidation;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Practice;

public sealed record GrammarTipDto(
    string Title,
    string Body,
    string? ExampleEn,
    string? ExampleVi);

public sealed record PracticeExerciseDto(
    Guid ExerciseId,
    ExerciseType Type,
    string Prompt,
    string? Explanation,
    string PayloadJson,
    SkillType Skill,
    CefrLevel CefrLevel,
    string Topic,
    bool IsFromMistakeNotebook,
    int MistakeConsecutiveCorrect,
    GrammarTipDto? GrammarTip);

public sealed record SkillStrengthDto(
    SkillType Skill,
    string DisplayName,
    double StrengthPercent,
    int UnresolvedMistakesCount,
    int PracticedCount,
    bool IsWeak);

public sealed record MistakeItemDto(
    Guid MistakeId,
    Guid ExerciseId,
    ExerciseType ExerciseType,
    string Prompt,
    SkillType Skill,
    string Topic,
    int WrongCount,
    int ConsecutiveCorrectCount,
    int RequiredToResolve,
    DateTime LastWrongAtUtc);

public sealed record PracticeOverviewDto(
    int UnresolvedMistakesCount,
    int DueFlashcardsCount,
    int PracticeXpEarnedToday,
    int PracticeDailyXpCap,
    int PracticeCoinsEarnedToday,
    int PracticeDailyCoinCap,
    IReadOnlyList<SkillStrengthDto> SkillStrengths,
    IReadOnlyList<string> AvailableTopics);

public sealed record PracticeSessionRequest(
    PracticeMode Mode,
    SkillType? Skill = null,
    CefrLevel? CefrLevel = null,
    string? Topic = null,
    int DurationMinutes = 5,
    Guid? UnitId = null);

public sealed record PracticeSessionDto(
    Guid SessionId,
    PracticeMode Mode,
    string Title,
    int DurationMinutes,
    GrammarTipDto? IntroGrammarTip,
    IReadOnlyList<PracticeExerciseDto> Exercises);

public sealed record PracticeAnswerItemDto(
    Guid ExerciseId,
    SkillType Skill,
    string Topic,
    bool IsCorrect,
    string? VocabularyFrontText = null,
    string? VocabularyBackText = null);

public sealed record SubmitPracticeResultRequest(
    Guid SessionId,
    PracticeMode Mode,
    SkillType? Skill,
    string? Topic,
    int DurationMinutes,
    IReadOnlyList<PracticeAnswerItemDto> Answers);

public sealed record SubmitPracticeResultDto(
    Guid SessionId,
    bool IsDuplicate,
    int TotalQuestions,
    int CorrectCount,
    double AccuracyPercent,
    int XpAwarded,
    int CoinsAwarded,
    bool HitDailyPracticeCap,
    int NewlyResolvedMistakesCount,
    int RemainingMistakesCount,
    int EnergyAwarded = 0);

public interface IPracticeService
{
    Task<PracticeOverviewDto> GetOverviewAsync(Guid userId, CancellationToken ct = default);
    Task<PracticeSessionDto> BuildSessionAsync(Guid userId, PracticeSessionRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<MistakeItemDto>> GetUnresolvedMistakesAsync(Guid userId, int limit = 50, CancellationToken ct = default);
    Task<Result<SubmitPracticeResultDto>> SubmitSessionResultAsync(Guid userId, SubmitPracticeResultRequest request, CancellationToken ct = default);
}

public sealed class SubmitPracticeResultRequestValidator : AbstractValidator<SubmitPracticeResultRequest>
{
    private static readonly int[] AllowedDurations = [5, 10, 15];

    public SubmitPracticeResultRequestValidator()
    {
        RuleFor(x => x.SessionId)
            .NotEmpty()
            .WithMessage("Thiếu SessionId chống trùng lặp.");

        RuleFor(x => x.DurationMinutes)
            .Must(d => AllowedDurations.Contains(d))
            .WithMessage("Độ dài phiên luyện tập phải là 5, 10 hoặc 15 phút.");

        RuleFor(x => x.Answers)
            .NotEmpty()
            .WithMessage("Danh sách câu trả lời không được rỗng.")
            .Must(a => a.Count <= 30)
            .WithMessage("Số câu trả lời tối đa trong 1 phiên là 30.");
    }
}
