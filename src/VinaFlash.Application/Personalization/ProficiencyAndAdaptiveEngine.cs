using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Personalization;

/// <summary>
/// Động cơ Cá nhân hóa & Đo trình độ thuần Application (0 dependency DB/UI):
/// - Placement Test 2.0 thích ứng (tăng/giảm độ khó A1 -> B2 theo câu trả lời).
/// - Công thức chấm điểm 5 kỹ năng (Nghe/Nói/Đọc/Viết/Từ vựng) có làm mượt Bayesian cho biểu đồ Radar.
/// - Đường cong quên (Ebbinghaus) để nhắc "Ôn lại bài cũ".
/// - Luôn gắn rõ tuyên bố giới hạn: đây là điểm ước lượng học tập, không phải chứng chỉ chính thức.
/// </summary>
public static class ProficiencyAndAdaptiveEngine
{
    public const string ProficiencyDisclaimerVi =
        "Lưu ý: Điểm trình độ và mức CEFR (A1–B2) là ước lượng dựa trên kết quả học tập trong VinaFlash nhằm cá nhân hóa lộ trình, không phải chứng chỉ tiếng Anh chính thức.";

    public sealed record SkillPerformanceSample(
        SkillType Skill,
        int TotalItems,
        int CorrectItems,
        double AverageDifficultyWeight = 1.5);

    public sealed record CompletedLessonHistoryItem(
        Guid LessonId,
        string LessonTitle,
        DateTime LastCompletedAtUtc,
        int PassedCount);

    public static string GetGoalLabelVi(LearningGoalType goal) => goal switch
    {
        LearningGoalType.DailyCommunication => "Giao tiếp hằng ngày",
        LearningGoalType.Travel => "Du lịch & Khám phá",
        LearningGoalType.Ielts => "Luyện thi IELTS",
        LearningGoalType.Toeic => "Luyện thi TOEIC",
        LearningGoalType.WorkCareer => "Tiếng Anh công việc",
        _ => "Giao tiếp hằng ngày"
    };

    public static IReadOnlyList<string> GetGoalFocusTopics(LearningGoalType goal) => goal switch
    {
        LearningGoalType.DailyCommunication => ["Chào hỏi & Đời sống", "Mua sắm & Ẩm thực", "Hội thoại phản xạ"],
        LearningGoalType.Travel => ["Sân bay & Khách sạn", "Hỏi đường & Di chuyển", "Đặt món ăn"],
        LearningGoalType.Ielts => ["Đọc hiểu học thuật", "Ngữ pháp nâng cao", "Luyện nói theo chủ đề"],
        LearningGoalType.Toeic => ["Nghe hội thoại công sở", "Từ vựng kinh doanh", "Đọc email & thông báo"],
        LearningGoalType.WorkCareer => ["Phỏng vấn xin việc", "Họp nhóm & Thuyết trình", "Viết email chuyên nghiệp"],
        _ => ["Giao tiếp cơ bản"]
    };

    public static string GetCefrLabelVi(CefrLevel level) => level switch
    {
        CefrLevel.A1 => "A1 – Sơ cấp (Khởi đầu)",
        CefrLevel.A2 => "A2 – Cơ bản (Giao tiếp quen thuộc)",
        CefrLevel.B1 => "B1 – Trung cấp (Độc lập)",
        CefrLevel.B2 => "B2 – Trung cao cấp (Tự tin)",
        _ => "A1 – Sơ cấp"
    };

    public static string GetSkillLabelVi(SkillType skill) => skill switch
    {
        SkillType.Listening => "Nghe",
        SkillType.Speaking => "Nói",
        SkillType.Reading => "Đọc",
        SkillType.Writing => "Viết",
        SkillType.Vocabulary => "Từ vựng",
        SkillType.Grammar => "Ngữ pháp",
        _ => "Tổng hợp"
    };

    /// <summary>
    /// Điều chỉnh độ khó thích ứng cho câu hỏi tiếp theo của Placement Test 2.0:
    /// - Đúng 2 câu liên tiếp -> tăng 1 bậc CEFR (tối đa B2).
    /// - Sai ở mức B1/B2 hoặc sai 2 câu liên tiếp -> giảm 1 bậc CEFR (tối thiểu A1).
    /// </summary>
    public static CefrLevel GetNextAdaptiveDifficulty(
        CefrLevel currentLevel,
        bool lastAnswerCorrect,
        int consecutiveCorrect,
        int consecutiveWrong)
    {
        if (lastAnswerCorrect && consecutiveCorrect >= 2)
        {
            return (CefrLevel)Math.Min((int)CefrLevel.B2, (int)currentLevel + 1);
        }

        if (!lastAnswerCorrect && (consecutiveWrong >= 2 || currentLevel >= CefrLevel.B1))
        {
            return (CefrLevel)Math.Max((int)CefrLevel.A1, (int)currentLevel - 1);
        }

        return currentLevel;
    }

    public static AdaptivePlacementQuestionDto? SelectNextAdaptiveQuestion(
        IReadOnlyList<AdaptivePlacementQuestionDto> bank,
        ISet<string> alreadyAskedIds,
        CefrLevel desiredLevel)
    {
        var remaining = bank.Where(q => !alreadyAskedIds.Contains(q.QuestionId)).ToList();
        if (remaining.Count == 0) return null;

        return remaining
            .OrderBy(q => Math.Abs((int)q.DifficultyCefr - (int)desiredLevel))
            .ThenBy(q => q.QuestionId, StringComparer.Ordinal)
            .First();
    }

    /// <summary>
    /// Chấm điểm Placement Test 2.0 thích ứng theo trọng số độ khó từng câu (A1=1.0, A2=1.6, B1=2.3, B2=3.0).
    /// </summary>
    public static RadarSkillScoresDto EvaluateAdaptivePlacement(IReadOnlyList<AdaptivePlacementAnswerDto> answers)
    {
        if (answers.Count == 0)
        {
            return new RadarSkillScoresDto(20, 20, 20, 20, 20, 20, CefrLevel.A1, GetCefrLabelVi(CefrLevel.A1), ProficiencyDisclaimerVi);
        }

        double maxPossibleWeighted = 0;
        double earnedWeighted = 0;

        foreach (var ans in answers)
        {
            double w = DifficultyWeight(ans.DifficultyCefr);
            maxPossibleWeighted += w;
            if (ans.IsCorrect) earnedWeighted += w;
        }

        // Kết hợp tỷ lệ đúng có trọng số + thưởng trần theo bậc khó nhất trả lời đúng
        double ratio = maxPossibleWeighted > 0 ? earnedWeighted / maxPossibleWeighted : 0;
        int highestCorrectTier = answers.Where(a => a.IsCorrect).Select(a => (int)a.DifficultyCefr).DefaultIfEmpty(0).Max();
        double tierCap = highestCorrectTier switch
        {
            0 => 38,
            1 => 62,
            2 => 82,
            _ => 100
        };

        int overall = (int)Math.Clamp(Math.Round(ratio * tierCap), 10, 100);

        int ScoreFor(SkillType skill)
        {
            var sub = answers.Where(a => a.Skill == skill).ToList();
            if (sub.Count == 0) return Math.Clamp(overall - 4, 10, 95);
            double subRatio = (double)sub.Count(a => a.IsCorrect) / sub.Count;
            // Làm mượt về overall để không nhảy cực đoan khi chỉ có 1-2 câu
            return (int)Math.Clamp(Math.Round(subRatio * 65 + overall * 0.35), 10, 100);
        }

        int listening = ScoreFor(SkillType.Listening);
        int speaking = ScoreFor(SkillType.Speaking);
        int reading = ScoreFor(SkillType.Reading);
        int writing = ScoreFor(SkillType.Writing);
        int vocab = ScoreFor(SkillType.Vocabulary);

        var cefr = MapScoreToCefr(overall);
        return new RadarSkillScoresDto(
            listening, speaking, reading, writing, vocab,
            overall, cefr, GetCefrLabelVi(cefr), ProficiencyDisclaimerVi);
    }

    /// <summary>
    /// Công thức tính điểm trình độ 5 kỹ năng từ dữ liệu luyện tập thực tế,
    /// áp dụng Bayesian smoothing (prior = baselineScore với trọng số 4 câu) để 1 câu đúng không bị ảo 100 điểm.
    /// </summary>
    public static RadarSkillScoresDto ComputeSkillProficiency(
        IEnumerable<SkillPerformanceSample> samples,
        int baselineScore = 30)
    {
        int clampedBase = Math.Clamp(baselineScore, 15, 75);
        var bySkill = samples.ToDictionary(s => s.Skill);

        int Smooth(SkillType skill)
        {
            if (!bySkill.TryGetValue(skill, out var s) || s.TotalItems <= 0)
            {
                return clampedBase;
            }

            const double priorWeight = 4.0;
            double observedPercent = Math.Clamp((double)s.CorrectItems / s.TotalItems, 0, 1) * 100.0;
            double difficultyFactor = Math.Clamp(s.AverageDifficultyWeight / 1.8, 0.75, 1.15);
            double adjustedObserved = Math.Min(100.0, observedPercent * difficultyFactor);

            double smoothed = (clampedBase * priorWeight + adjustedObserved * s.TotalItems) / (priorWeight + s.TotalItems);
            return (int)Math.Clamp(Math.Round(smoothed), 10, 100);
        }

        int listening = Smooth(SkillType.Listening);
        int speaking = Smooth(SkillType.Speaking);
        int reading = Smooth(SkillType.Reading);
        int writing = Smooth(SkillType.Writing);
        int vocab = Smooth(SkillType.Vocabulary);

        int overall = (int)Math.Round((listening + speaking + reading + writing + vocab) / 5.0);
        var cefr = MapScoreToCefr(overall);

        return new RadarSkillScoresDto(
            listening, speaking, reading, writing, vocab,
            overall, cefr, GetCefrLabelVi(cefr), ProficiencyDisclaimerVi);
    }

    public static CefrLevel MapScoreToCefr(int overallScore) => overallScore switch
    {
        < 35 => CefrLevel.A1,
        < 60 => CefrLevel.A2,
        < 80 => CefrLevel.B1,
        _ => CefrLevel.B2
    };

    /// <summary>
    /// Phát hiện bài học cũ có dấu hiệu bị quên dựa theo đường cong Ebbinghaus: R = e^(-days / stability).
    /// stability tăng theo số lần học đạt (5 * passedCount, tối đa 30 ngày).
    /// </summary>
    public static IReadOnlyList<LessonDecayReminderDto> DetectDecayingLessons(
        IEnumerable<CompletedLessonHistoryItem> completedLessons,
        DateTime utcNow,
        int maxReminders = 5)
    {
        var now = utcNow.Kind == DateTimeKind.Local
            ? utcNow.ToUniversalTime()
            : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);

        var reminders = new List<LessonDecayReminderDto>();
        foreach (var item in completedLessons)
        {
            var lastUtc = item.LastCompletedAtUtc.Kind == DateTimeKind.Local
                ? item.LastCompletedAtUtc.ToUniversalTime()
                : DateTime.SpecifyKind(item.LastCompletedAtUtc, DateTimeKind.Utc);

            double days = Math.Max(0, (now - lastUtc).TotalDays);
            if (days < 2.0) continue;

            double stabilityDays = Math.Clamp(Math.Max(1, item.PassedCount) * 5.0, 5.0, 30.0);
            double retention = Math.Exp(-days / stabilityDays);
            int retentionPct = (int)Math.Clamp(Math.Round(retention * 100), 5, 100);

            if (retentionPct < 65)
            {
                int wholeDays = Math.Max(2, (int)Math.Floor(days));
                reminders.Add(new LessonDecayReminderDto(
                    LessonId: item.LessonId,
                    LessonTitle: item.LessonTitle,
                    DaysSinceLastStudy: wholeDays,
                    RetentionEstimatePercent: retentionPct,
                    ReasonVi: $"Đã {wholeDays} ngày chưa ôn lại (ước lượng nhớ còn ~{retentionPct}%). Ôn nhanh 3 phút để nhớ bền!"));
            }
        }

        return reminders
            .OrderBy(r => r.RetentionEstimatePercent)
            .ThenByDescending(r => r.DaysSinceLastStudy)
            .Take(Math.Max(1, maxReminders))
            .ToList();
    }

    /// <summary>
    /// Ngân hàng 12 câu hỏi chuẩn hóa A1–B2 cho Placement Test 2.0 thích ứng (3 câu mỗi bậc).
    /// </summary>
    public static IReadOnlyList<AdaptivePlacementQuestionDto> GetDefaultAdaptiveBank() =>
    [
        // A1
        new("pt_a1_1", CefrLevel.A1, SkillType.Vocabulary, "Chọn nghĩa đúng của từ 'breakfast':", ["Bữa sáng", "Bữa trưa", "Bữa tối", "Bữa phụ"], "Bữa sáng", "Breakfast là bữa ăn sáng."),
        new("pt_a1_2", CefrLevel.A1, SkillType.Writing, "Chọn câu đúng ngữ pháp: 'She ___ a student.'", ["is", "are", "am", "be"], "is", "Chủ ngữ ngôi 3 số ít (She) đi với 'is'."),
        new("pt_a1_3", CefrLevel.A1, SkillType.Listening, "Khi ai đó nói 'Nice to meet you', câu đáp tự nhiên nhất là:", ["Nice to meet you too!", "Good night!", "See you yesterday!", "I am 20 years."], "Nice to meet you too!", "Câu chào lịch sự khi lần đầu gặp mặt."),

        // A2
        new("pt_a2_1", CefrLevel.A2, SkillType.Reading, "Chọn thì đúng: 'Yesterday, we ___ to the museum.'", ["went", "go", "going", "have go"], "went", "Yesterday chỉ quá khứ đơn -> dùng 'went'."),
        new("pt_a2_2", CefrLevel.A2, SkillType.Vocabulary, "Từ nào dùng để chỉ 'hành lý' khi đi máy bay?", ["luggage", "receipt", "weather", "kitchen"], "luggage", "Luggage / baggage là hành lý."),
        new("pt_a2_3", CefrLevel.A2, SkillType.Speaking, "Cách lịch sự để gọi món tại nhà hàng:", ["Could I have a coffee, please?", "Give me coffee now.", "I want coffee you.", "Coffee is me."], "Could I have a coffee, please?", "Cấu trúc 'Could I have..., please?' rất tự nhiên và lịch sự."),

        // B1
        new("pt_b1_1", CefrLevel.B1, SkillType.Reading, "Chọn liên từ phù hợp: '___ it was raining heavily, they still went hiking.'", ["Although", "Because", "Despite", "Unless"], "Although", "Although + mệnh đề (S + V) diễn tả sự tương phản."),
        new("pt_b1_2", CefrLevel.B1, SkillType.Writing, "Chọn câu điều kiện loại 2 đúng: 'If I ___ more time, I would learn Japanese.'", ["had", "have", "will have", "am having"], "had", "Câu điều kiện loại 2: If + S + V2/ed, S + would + V."),
        new("pt_b1_3", CefrLevel.B1, SkillType.Vocabulary, "'The meeting was put off until Friday.' Cụm 'put off' nghĩa là:", ["hoãn lại", "bắt đầu sớm", "hủy vĩnh viễn", "ghi chép lại"], "hoãn lại", "Put off = postpone (hoãn lại)."),

        // B2
        new("pt_b2_1", CefrLevel.B2, SkillType.Reading, "Chọn cấu trúc đảo ngữ đúng: 'Not only ___ the project on time, but she also reduced costs.'", ["did she complete", "she completed", "completed she", "has she complete"], "did she complete", "Đảo ngữ sau 'Not only' đầu câu: Not only + trợ động từ + S + V."),
        new("pt_b2_2", CefrLevel.B2, SkillType.Vocabulary, "Chọn từ học thuật phù hợp: 'The new policy aims to ___ carbon emissions by 40%.'", ["mitigate", "exaggerate", "fluctuate", "hesitate"], "mitigate", "Mitigate = giảm thiểu tác động tiêu cực."),
        new("pt_b2_3", CefrLevel.B2, SkillType.Writing, "Chọn dạng đúng: 'By the time you arrive tomorrow, we ___ the presentation.'", ["will have finished", "finished", "are finishing", "have finish"], "will have finished", "Thì tương lai hoàn thành (will have + V3) cho hành động xong trước 1 mốc tương lai.")
    ];

    private static double DifficultyWeight(CefrLevel level) => level switch
    {
        CefrLevel.A1 => 1.0,
        CefrLevel.A2 => 1.6,
        CefrLevel.B1 => 2.3,
        CefrLevel.B2 => 3.0,
        _ => 1.0
    };
}
