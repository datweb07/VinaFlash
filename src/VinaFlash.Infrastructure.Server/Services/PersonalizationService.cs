using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Personalization;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class PersonalizationService : IPersonalizationService
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;

    public PersonalizationService(AppDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<PersonalizedDashboardDto> GetDashboardAsync(Guid userId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var goal = await GetOrCreateGoalAsync(userId, now, ct);

        var snapshots = await _db.ProficiencySnapshots
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.RecordedAtUtc)
            .Take(12)
            .ToListAsync(ct);

        snapshots.Reverse();

        RadarSkillScoresDto currentRadar;
        if (snapshots.Count > 0)
        {
            var latest = snapshots[^1];
            currentRadar = new RadarSkillScoresDto(
                latest.ListeningScore,
                latest.SpeakingScore,
                latest.ReadingScore,
                latest.WritingScore,
                latest.VocabularyScore,
                latest.OverallScore,
                latest.EstimatedCefr,
                ProficiencyAndAdaptiveEngine.GetCefrLabelVi(latest.EstimatedCefr),
                ProficiencyAndAdaptiveEngine.ProficiencyDisclaimerVi);
        }
        else
        {
            // Tính ước lượng ban đầu từ số liệu học thực tế (Bayesian smoothing)
            var stats = await _db.UserProfileStats.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
            int baseScore = stats is null ? 25 : Math.Clamp(25 + stats.TotalXp / 25, 25, 65);
            currentRadar = ProficiencyAndAdaptiveEngine.ComputeSkillProficiency(
                Array.Empty<ProficiencyAndAdaptiveEngine.SkillPerformanceSample>(),
                baselineScore: baseScore);
        }

        // Lỗi hay mắc từ Sổ lỗi sai (GĐ4)
        var unresolvedMistakes = await _db.UserMistakes
            .AsNoTracking()
            .Where(m => m.UserId == userId && !m.IsResolved)
            .ToListAsync(ct);

        var weakTopics = unresolvedMistakes
            .GroupBy(m => (m.Skill, m.Topic))
            .Select(g => new WeakTopicRecommendationDto(
                Skill: g.Key.Skill,
                SkillLabelVi: ProficiencyAndAdaptiveEngine.GetSkillLabelVi(g.Key.Skill),
                Topic: g.Key.Topic,
                UnresolvedMistakes: g.Count(),
                SuggestedActionVi: $"Ôn nhanh {g.Count()} câu hay sai ở kỹ năng {ProficiencyAndAdaptiveEngine.GetSkillLabelVi(g.Key.Skill)} - {g.Key.Topic}"))
            .OrderByDescending(w => w.UnresolvedMistakes)
            .Take(5)
            .ToList();

        // Nhắc "Ôn lại bài cũ" theo đường cong quên Ebbinghaus
        var passedAttempts = await _db.LessonAttempts
            .AsNoTracking()
            .Include(a => a.Lesson)
            .Where(a => a.UserId == userId && a.IsPassed && a.Lesson != null)
            .ToListAsync(ct);

        var lessonHistories = passedAttempts
            .GroupBy(a => new { a.LessonId, Title = a.Lesson!.Title })
            .Select(g => new ProficiencyAndAdaptiveEngine.CompletedLessonHistoryItem(
                LessonId: g.Key.LessonId,
                LessonTitle: g.Key.Title,
                LastCompletedAtUtc: g.Max(x => x.CompletedAt),
                PassedCount: g.Count()))
            .ToList();

        var decayReminders = ProficiencyAndAdaptiveEngine.DetectDecayingLessons(lessonHistories, now, maxReminders: 5);

        var historyDtos = snapshots.Select(s => new ProficiencyHistoryPointDto(
            s.RecordedAtUtc, s.OverallScore, s.EstimatedCefr, s.Source)).ToList();

        return new PersonalizedDashboardDto(
            Goal: ToGoalDto(goal),
            CurrentRadar: currentRadar,
            History: historyDtos,
            WeakTopics: weakTopics,
            DecayReminders: decayReminders,
            DisclaimerVi: ProficiencyAndAdaptiveEngine.ProficiencyDisclaimerVi);
    }

    public async Task<UserLearningGoalDto> UpdateGoalAsync(
        Guid userId,
        UpdateLearningGoalRequest request,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var goal = await GetOrCreateGoalAsync(userId, now, ct);

        goal.GoalType = request.GoalType;
        goal.TargetCefr = request.TargetCefr;
        goal.DailyMinutesTarget = Math.Clamp(request.DailyMinutesTarget, 5, 120);
        goal.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);

        return ToGoalDto(goal);
    }

    public IReadOnlyList<AdaptivePlacementQuestionDto> GetAdaptiveQuestionBank() =>
        ProficiencyAndAdaptiveEngine.GetDefaultAdaptiveBank();

    public async Task<Result<AdaptivePlacementResultDto>> SubmitAdaptivePlacementAsync(
        Guid userId,
        SubmitAdaptivePlacementRequest request,
        CancellationToken ct = default)
    {
        if (request.Answers is null || request.Answers.Count < 3)
        {
            return Result<AdaptivePlacementResultDto>.Failure(
                "TOO_FEW_ANSWERS",
                "Cần hoàn thành ít nhất 3 câu hỏi để ước lượng trình độ.");
        }

        var radar = ProficiencyAndAdaptiveEngine.EvaluateAdaptivePlacement(request.Answers);
        var now = _clock.UtcNow;

        var goal = await GetOrCreateGoalAsync(userId, now, ct);
        goal.CurrentEstimatedCefr = radar.EstimatedCefr;
        goal.LastPlacementTestAtUtc = now;
        if (request.SelectedGoal.HasValue)
        {
            goal.GoalType = request.SelectedGoal.Value;
        }
        goal.MarkUpdated(now);

        _db.ProficiencySnapshots.Add(new ProficiencySnapshot
        {
            UserId = userId,
            RecordedAtUtc = now,
            Source = "PlacementTest2",
            ListeningScore = radar.Listening,
            SpeakingScore = radar.Speaking,
            ReadingScore = radar.Reading,
            WritingScore = radar.Writing,
            VocabularyScore = radar.Vocabulary,
            OverallScore = radar.OverallScore,
            EstimatedCefr = radar.EstimatedCefr,
            CreatedAt = now,
            UpdatedAt = now
        });

        await _db.SaveChangesAsync(ct);

        return Result<AdaptivePlacementResultDto>.Success(new AdaptivePlacementResultDto(
            Proficiency: radar,
            RecommendedFocusAreas: ProficiencyAndAdaptiveEngine.GetGoalFocusTopics(goal.GoalType)));
    }

    private async Task<UserLearningGoal> GetOrCreateGoalAsync(Guid userId, DateTime now, CancellationToken ct)
    {
        var goal = await _db.UserLearningGoals.FirstOrDefaultAsync(g => g.UserId == userId, ct);
        if (goal is not null) return goal;

        goal = new UserLearningGoal
        {
            UserId = userId,
            GoalType = LearningGoalType.DailyCommunication,
            CurrentEstimatedCefr = CefrLevel.A1,
            TargetCefr = CefrLevel.B1,
            DailyMinutesTarget = 15,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.UserLearningGoals.Add(goal);
        await _db.SaveChangesAsync(ct);
        return goal;
    }

    private static UserLearningGoalDto ToGoalDto(UserLearningGoal g) => new(
        GoalType: g.GoalType,
        GoalLabelVi: ProficiencyAndAdaptiveEngine.GetGoalLabelVi(g.GoalType),
        CurrentEstimatedCefr: g.CurrentEstimatedCefr,
        TargetCefr: g.TargetCefr,
        DailyMinutesTarget: g.DailyMinutesTarget,
        LastPlacementTestAtUtc: g.LastPlacementTestAtUtc,
        FocusTopics: ProficiencyAndAdaptiveEngine.GetGoalFocusTopics(g.GoalType));
}
