using VinaFlash.Application.Exercises;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Practice;

public sealed record PracticeRewardResult(
    int XpAwarded,
    int CoinsAwarded,
    double AccuracyPercent,
    bool HitDailyPracticeCap);

/// <summary>
/// Công thức thưởng cho Trung tâm tự luyện tập - cố tình thấp hơn bài lộ trình và có trần ngày riêng để chống farm:
/// - 5 phút (5 câu): tối đa 8 XP, 4 Xu
/// - 10 phút (10 câu): tối đa 14 XP, 7 Xu
/// - 15 phút (15 câu): tối đa 18 XP, 9 Xu
/// - Trần luyện tập/ngày: 30 XP/ngày và 20 Xu/ngày.
/// </summary>
public static class PracticeRewardCalculator
{
    public const int DailyPracticeXpCap = 30;
    public const int DailyPracticeCoinCap = 20;
    public const double MinAccuracyToEarn = 0.5;

    public static int GetTargetQuestionCount(int durationMinutes) => durationMinutes switch
    {
        <= 5 => 5,
        <= 10 => 10,
        _ => 15
    };

    public static PracticeRewardResult Calculate(
        int durationMinutes,
        int totalQuestions,
        int correctCount,
        int practiceXpAlreadyEarnedToday,
        int practiceCoinsAlreadyEarnedToday)
    {
        if (totalQuestions <= 0 || correctCount <= 0)
        {
            return new PracticeRewardResult(0, 0, 0, false);
        }

        int safeCorrect = Math.Clamp(correctCount, 0, totalQuestions);
        double ratio = (double)safeCorrect / totalQuestions;
        double accuracyPercent = Math.Round(ratio * 100.0, 1);

        if (ratio < MinAccuracyToEarn)
        {
            return new PracticeRewardResult(0, 0, accuracyPercent, false);
        }

        (int maxXp, int maxCoins) = durationMinutes switch
        {
            <= 5 => (8, 4),
            <= 10 => (14, 7),
            _ => (18, 9)
        };

        int rawXp = Math.Max(1, (int)Math.Round(maxXp * ratio, MidpointRounding.AwayFromZero));
        int rawCoins = Math.Max(1, (int)Math.Round(maxCoins * ratio, MidpointRounding.AwayFromZero));

        int remainingXp = Math.Max(0, DailyPracticeXpCap - Math.Max(0, practiceXpAlreadyEarnedToday));
        int remainingCoins = Math.Max(0, DailyPracticeCoinCap - Math.Max(0, practiceCoinsAlreadyEarnedToday));

        int awardedXp = Math.Min(rawXp, remainingXp);
        int awardedCoins = Math.Min(rawCoins, remainingCoins);
        bool hitCap = awardedXp < rawXp || awardedCoins < rawCoins;

        return new PracticeRewardResult(awardedXp, awardedCoins, accuracyPercent, hitCap);
    }
}

public sealed record TaggedExerciseCandidate(
    Guid ExerciseId,
    ExerciseType Type,
    string Prompt,
    string? Explanation,
    string PayloadJson,
    SkillType Skill,
    CefrLevel CefrLevel,
    string Topic,
    GrammarTipDto? GrammarTip,
    bool IsUnresolvedMistake,
    int MistakeWrongCount,
    int MistakeConsecutiveCorrect,
    bool IsDueVocabularyRelated = false);

public sealed record SkillHistorySample(
    SkillType Skill,
    int TotalAnswered,
    int CorrectAnswered,
    int UnresolvedMistakes);

/// <summary>
/// Thuật toán xác định kỹ năng yếu & bộ chọn câu hỏi thông minh dùng chung ở tầng Application.
/// </summary>
public static class PracticeSessionSelector
{
    public static SkillType InferSkillFromExerciseType(ExerciseType type) => type switch
    {
        ExerciseType.MultipleChoice or ExerciseType.MatchPairs => SkillType.Vocabulary,
        ExerciseType.FillBlank or ExerciseType.WordOrder or ExerciseType.ErrorCorrection => SkillType.Grammar,
        ExerciseType.ListenChoose or ExerciseType.ListenAndType => SkillType.Listening,
        ExerciseType.Speaking => SkillType.Speaking,
        ExerciseType.TranslateEnToVi => SkillType.Reading,
        ExerciseType.TranslateViToEn or ExerciseType.GuidedTranslation => SkillType.Writing,
        _ => SkillType.Vocabulary
    };

    public static string GetSkillDisplayName(SkillType skill) => skill switch
    {
        SkillType.Vocabulary => "Từ vựng",
        SkillType.Grammar => "Ngữ pháp",
        SkillType.Listening => "Nghe",
        SkillType.Speaking => "Nói",
        SkillType.Reading => "Đọc hiểu",
        SkillType.Writing => "Viết",
        _ => "Tổng hợp"
    };

    /// <summary>
    /// Tính điểm sức mạnh (0..100) cho từng kỹ năng và sắp xếp kỹ năng yếu nhất lên đầu.
    /// Mỗi lỗi sai chưa khắc phục phạt -8 điểm để ưu tiên ôn đúng chỗ yếu.
    /// </summary>
    public static IReadOnlyList<SkillStrengthDto> AnalyzeSkillStrengths(IEnumerable<SkillHistorySample> samples)
    {
        var map = samples.ToDictionary(s => s.Skill);
        var results = new List<SkillStrengthDto>(6);

        foreach (SkillType skill in Enum.GetValues<SkillType>())
        {
            map.TryGetValue(skill, out var s);
            int total = s?.TotalAnswered ?? 0;
            int correct = s?.CorrectAnswered ?? 0;
            int mistakes = s?.UnresolvedMistakes ?? 0;

            double baseAccuracy = total > 0
                ? ((double)Math.Clamp(correct, 0, total) / total) * 100.0
                : 65.0; // Chưa luyện bao giờ -> mặc định mức trung bình yếu để khuyến khích thử

            double strength = Math.Clamp(Math.Round(baseAccuracy - (mistakes * 8.0), 1), 0.0, 100.0);
            bool isWeak = strength < 70.0 || mistakes >= 2;

            results.Add(new SkillStrengthDto(
                Skill: skill,
                DisplayName: GetSkillDisplayName(skill),
                StrengthPercent: strength,
                UnresolvedMistakesCount: mistakes,
                PracticedCount: total,
                IsWeak: isWeak));
        }

        return results
            .OrderBy(r => r.StrengthPercent)
            .ThenByDescending(r => r.UnresolvedMistakesCount)
            .ToList();
    }

    /// <summary>
    /// Chọn danh sách câu hỏi tối ưu theo chế độ (SmartDaily / BySkillAndTopic / MistakeNotebook) và thời lượng (5/10/15 phút).
    /// </summary>
    public static IReadOnlyList<PracticeExerciseDto> SelectQuestions(
        IReadOnlyList<TaggedExerciseCandidate> pool,
        PracticeSessionRequest request,
        IReadOnlyList<SkillStrengthDto>? skillStrengths = null)
    {
        int targetCount = PracticeRewardCalculator.GetTargetQuestionCount(request.DurationMinutes);
        pool = pool.Where(x => ExerciseInput.IsPracticable(x.Type, x.PayloadJson)).ToList();
        if (pool.Count == 0)
        {
            return Array.Empty<PracticeExerciseDto>();
        }

        List<TaggedExerciseCandidate> chosen;

        switch (request.Mode)
        {
            case PracticeMode.MistakeNotebook:
                chosen = pool
                    .Where(x => x.IsUnresolvedMistake)
                    .Where(x => string.IsNullOrWhiteSpace(request.Topic) || string.Equals(x.Topic, request.Topic.Trim(), StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(x => x.MistakeWrongCount)
                    .ThenBy(x => x.MistakeConsecutiveCorrect)
                    .Take(targetCount)
                    .ToList();
                break;

            case PracticeMode.BySkillAndTopic:
            {
                IEnumerable<TaggedExerciseCandidate> filtered = pool;
                if (request.Skill.HasValue)
                {
                    filtered = filtered.Where(x => x.Skill == request.Skill.Value);
                }
                if (request.CefrLevel.HasValue)
                {
                    filtered = filtered.Where(x => x.CefrLevel == request.CefrLevel.Value);
                }
                if (!string.IsNullOrWhiteSpace(request.Topic))
                {
                    filtered = filtered.Where(x => string.Equals(x.Topic, request.Topic.Trim(), StringComparison.OrdinalIgnoreCase));
                }

                chosen = filtered
                    .OrderByDescending(x => x.IsUnresolvedMistake)
                    .ThenByDescending(x => x.MistakeWrongCount)
                    .Take(targetCount)
                    .ToList();
                break;
            }

            case PracticeMode.SmartDaily:
            default:
            {
                var weakSkills = (skillStrengths ?? Array.Empty<SkillStrengthDto>())
                    .Where(s => s.IsWeak)
                    .Select(s => s.Skill)
                    .ToHashSet();

                int mistakeQuota = Math.Max(1, (int)Math.Round(targetCount * 0.40));
                int dueVocabQuota = Math.Max(1, (int)Math.Round(targetCount * 0.35));

                var picked = new List<TaggedExerciseCandidate>(targetCount);
                var pickedIds = new HashSet<Guid>();

                void TakeFrom(IEnumerable<TaggedExerciseCandidate> source, int maxToTake)
                {
                    foreach (var item in source)
                    {
                        if (picked.Count >= targetCount || maxToTake <= 0) break;
                        if (pickedIds.Add(item.ExerciseId))
                        {
                            picked.Add(item);
                            maxToTake--;
                        }
                    }
                }

                // 1. Ưu tiên 40% câu từ Sổ lỗi sai & kỹ năng yếu nhất
                TakeFrom(
                    pool.Where(x => x.IsUnresolvedMistake)
                        .OrderByDescending(x => x.MistakeWrongCount),
                    mistakeQuota);

                if (picked.Count < mistakeQuota && weakSkills.Count > 0)
                {
                    TakeFrom(
                        pool.Where(x => weakSkills.Contains(x.Skill)),
                        mistakeQuota - picked.Count);
                }

                // 2. Ưu tiên 35% câu liên quan từ vựng đến hạn ôn (SM-2)
                TakeFrom(
                    pool.Where(x => x.IsDueVocabularyRelated),
                    dueVocabQuota);

                // 3. Bù phần còn lại từ câu kỹ năng yếu rồi đa dạng chủ đề
                if (picked.Count < targetCount && weakSkills.Count > 0)
                {
                    TakeFrom(pool.Where(x => weakSkills.Contains(x.Skill)), targetCount - picked.Count);
                }

                TakeFrom(pool, targetCount - picked.Count);
                chosen = picked;
                break;
            }
        }

        return chosen.Select(c => new PracticeExerciseDto(
            ExerciseId: c.ExerciseId,
            Type: c.Type,
            Prompt: c.Prompt,
            Explanation: c.Explanation,
            PayloadJson: c.PayloadJson,
            Skill: c.Skill,
            CefrLevel: c.CefrLevel,
            Topic: c.Topic,
            IsFromMistakeNotebook: c.IsUnresolvedMistake,
            MistakeConsecutiveCorrect: c.MistakeConsecutiveCorrect,
            GrammarTip: c.GrammarTip)).ToList();
    }
}
