using VinaFlash.Application.Events;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class PracticeService : IPracticeService
{
    private const int MinQuestionsForEnergy = 3;

    private readonly AppDbContext _db;
    private readonly IXpStreakCalculator _xpCalculator;
    private readonly IEconomyService _economyService;
    private readonly ILessonProgressService _progressService;
    private readonly IStreakService _streakService;
    private readonly ISeasonalEventService _seasonalEventService;
    private readonly IDateTimeProvider _clock;
    private readonly IEnergyService _energy;

    private readonly VinaFlash.Application.Plans.IEntitlementService _entitlements;

    public PracticeService(
        AppDbContext db,
        IXpStreakCalculator xpCalculator,
        IEconomyService economyService,
        ILessonProgressService progressService,
        IStreakService streakService,
        ISeasonalEventService seasonalEventService,
        IDateTimeProvider clock,
        IEnergyService energy,
        VinaFlash.Application.Plans.IEntitlementService entitlements)
    {
        _db = db;
        _xpCalculator = xpCalculator;
        _economyService = economyService;
        _progressService = progressService;
        _streakService = streakService;
        _seasonalEventService = seasonalEventService;
        _clock = clock;
        _energy = energy;
        _entitlements = entitlements;
    }

    public async Task<PracticeOverviewDto> GetOverviewAsync(Guid userId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var stats = await _progressService.GetOrCreateStatsAsync(userId, ct);
        var todayLocal = _xpCalculator.ResolveLocalDate(now, stats.TimeZoneId);

        int unresolvedMistakes = await _db.UserMistakes
            .AsNoTracking()
            .CountAsync(m => m.UserId == userId && !m.IsResolved, ct);

        int dueFlashcards = await _db.Cards
            .AsNoTracking()
            .CountAsync(c =>
                c.Deck != null &&
                c.Deck.UserId == userId &&
                (c.NextReviewAt == null || c.NextReviewAt <= now), ct);

        var (todayXp, todayCoins) = await GetTodayPracticeEarningsAsync(userId, stats.TimeZoneId, todayLocal, ct);
        var strengths = await ComputeSkillStrengthsAsync(userId, ct);

        var topics = await GetTopicsAsync(ct);

        return new PracticeOverviewDto(
            UnresolvedMistakesCount: unresolvedMistakes,
            DueFlashcardsCount: dueFlashcards,
            PracticeXpEarnedToday: todayXp,
            PracticeDailyXpCap: PracticeRewardCalculator.DailyPracticeXpCap,
            PracticeCoinsEarnedToday: todayCoins,
            PracticeDailyCoinCap: PracticeRewardCalculator.DailyPracticeCoinCap,
            SkillStrengths: strengths,
            AvailableTopics: topics);
    }

    /// <summary>Chủ đề của khóa đang hiện trong app (khóa đã xuất bản đứng đầu), theo thứ tự chương.</summary>
    private async Task<IReadOnlyList<string>> GetTopicsAsync(CancellationToken ct)
    {
        var courseId = await _db.Courses
            .AsNoTracking()
            .Where(c => c.Status == ContentStatus.Published)
            .OrderBy(c => c.SortOrder)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(ct);
        if (courseId is null) return [];

        var rows = await (
            from tag in _db.ExerciseTags.AsNoTracking()
            join exercise in _db.Exercises on tag.ExerciseId equals exercise.Id
            join lesson in _db.Lessons on exercise.LessonId equals lesson.Id
            join unit in _db.Units on lesson.UnitId equals unit.Id
            where unit.CourseId == courseId && unit.Status == ContentStatus.Published && lesson.Status == ContentStatus.Published
            select new { tag.Topic, unit.SortOrder }).Distinct().ToListAsync(ct);

        return rows.OrderBy(r => r.SortOrder).ThenBy(r => r.Topic, StringComparer.Ordinal).Select(r => r.Topic).Distinct().ToList();
    }

    public async Task<PracticeSessionDto> BuildSessionAsync(
        Guid userId,
        PracticeSessionRequest request,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        // Không có quyền chọn chủ đề thì vẫn ôn trọn sổ lỗi như trước giờ
        if (request is { Mode: PracticeMode.MistakeNotebook, Topic: not null } && !(await _entitlements.GetAsync(userId, ct)).MistakesByTopic) request = request with { Topic = null };
        var strengths = await ComputeSkillStrengthsAsync(userId, ct);

        var mistakesMap = await _db.UserMistakes
            .AsNoTracking()
            .Where(m => m.UserId == userId && !m.IsResolved)
            .ToDictionaryAsync(m => m.ExerciseId, ct);

        // Lấy các từ vựng đến hạn ôn SM-2 để ưu tiên câu hỏi liên quan trong "Phiên thông minh hôm nay"
        var dueTerms = await _db.Cards
            .AsNoTracking()
            .Where(c => c.Deck != null && c.Deck.UserId == userId && (c.NextReviewAt == null || c.NextReviewAt <= now))
            .Select(c => c.FrontText)
            .Take(40)
            .ToListAsync(ct);

        var exercises = await _db.Exercises
            .AsNoTracking()
            .Include(e => e.Lesson)
            .ThenInclude(l => l!.Unit)
            .ThenInclude(u => u!.Course)
            .Where(e =>
                e.Lesson != null && e.Lesson.Status == ContentStatus.Published &&
                e.Lesson.Unit != null && e.Lesson.Unit.Status == ContentStatus.Published &&
                e.Lesson.Unit.Course != null && e.Lesson.Unit.Course.Status == ContentStatus.Published &&
                (request.UnitId == null || e.Lesson.UnitId == request.UnitId))
            .ToListAsync(ct);

        var tagsMap = await _db.ExerciseTags
            .AsNoTracking()
            .ToDictionaryAsync(t => t.ExerciseId, ct);

        var pool = new List<TaggedExerciseCandidate>(exercises.Count);
        foreach (var ex in exercises)
        {
            tagsMap.TryGetValue(ex.Id, out var tag);
            mistakesMap.TryGetValue(ex.Id, out var mistake);

            var skill = tag?.Skill ?? PracticeSessionSelector.InferSkillFromExerciseType(ex.Type);
            var cefr = tag?.CefrLevel ?? CefrLevel.A1;
            string topic = tag?.Topic ?? ex.Lesson?.Unit?.Title ?? "Giao tiếp cơ bản";

            GrammarTipDto? tip = !string.IsNullOrWhiteSpace(tag?.GrammarNoteTitle) && !string.IsNullOrWhiteSpace(tag?.GrammarNoteBody)
                ? new GrammarTipDto(tag.GrammarNoteTitle, tag.GrammarNoteBody, tag.GrammarExampleEn, tag.GrammarExampleVi)
                : null;

            bool matchesDueVocab = dueTerms.Count > 0 && dueTerms.Any(term =>
                !string.IsNullOrWhiteSpace(term) &&
                (ex.Prompt.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                 ex.PayloadJson.Contains(term, StringComparison.OrdinalIgnoreCase)));

            pool.Add(new TaggedExerciseCandidate(
                ExerciseId: ex.Id,
                Type: ex.Type,
                Prompt: ex.Prompt,
                Explanation: ex.Explanation,
                PayloadJson: ex.PayloadJson,
                Skill: skill,
                CefrLevel: cefr,
                Topic: topic,
                GrammarTip: tip,
                IsUnresolvedMistake: mistake is not null,
                MistakeWrongCount: mistake?.WrongCount ?? 0,
                MistakeConsecutiveCorrect: mistake?.ConsecutiveCorrectCount ?? 0,
                IsDueVocabularyRelated: matchesDueVocab));
        }

        var selected = PracticeSessionSelector.SelectQuestions(pool, request, strengths);
        var introTip = selected.FirstOrDefault(e => e.GrammarTip is not null)?.GrammarTip;

        string title = request.Mode switch
        {
            PracticeMode.SmartDaily => $"Phiên thông minh hôm nay ({request.DurationMinutes} phút)",
            PracticeMode.MistakeNotebook => "Ôn tập Sổ lỗi sai",
            PracticeMode.BySkillAndTopic when request.Skill.HasValue =>
                $"Luyện {PracticeSessionSelector.GetSkillDisplayName(request.Skill.Value)} ({request.DurationMinutes} phút)",
            _ => $"Tự luyện tập ({request.DurationMinutes} phút)"
        };

        return new PracticeSessionDto(
            SessionId: Guid.NewGuid(),
            Mode: request.Mode,
            Title: title,
            DurationMinutes: request.DurationMinutes,
            IntroGrammarTip: introTip,
            Exercises: selected);
    }

    public async Task<IReadOnlyList<MistakeItemDto>> GetUnresolvedMistakesAsync(
        Guid userId,
        int limit = 50,
        CancellationToken ct = default)
    {
        int safeLimit = Math.Clamp(limit, 1, 100);
        return await _db.UserMistakes
            .AsNoTracking()
            .Include(m => m.Exercise)
            .Where(m => m.UserId == userId && !m.IsResolved && m.Exercise != null)
            .OrderByDescending(m => m.WrongCount)
            .ThenByDescending(m => m.LastWrongAtUtc)
            .Take(safeLimit)
            .Select(m => new MistakeItemDto(
                m.Id,
                m.ExerciseId,
                m.Exercise!.Type,
                m.Exercise.Prompt,
                m.Skill,
                m.Topic,
                m.WrongCount,
                m.ConsecutiveCorrectCount,
                UserMistake.RequiredConsecutiveCorrectToResolve,
                m.LastWrongAtUtc))
            .ToListAsync(ct);
    }

    public async Task<Result<SubmitPracticeResultDto>> SubmitSessionResultAsync(
        Guid userId,
        SubmitPracticeResultRequest request,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;

        // 1. Idempotency theo SessionId
        var existingLog = await _db.PracticeSessionLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.SessionId, ct);

        if (existingLog is not null)
        {
            if (existingLog.UserId != userId)
            {
                return Result<SubmitPracticeResultDto>.Failure("SESSION_ID_CONFLICT", "SessionId đã thuộc về người dùng khác.");
            }

            int remainingDup = await _db.UserMistakes
                .AsNoTracking()
                .CountAsync(m => m.UserId == userId && !m.IsResolved, ct);

            double accDup = existingLog.TotalQuestions > 0
                ? Math.Round((double)existingLog.CorrectCount / existingLog.TotalQuestions * 100.0, 1)
                : 0;

            return Result<SubmitPracticeResultDto>.Success(new SubmitPracticeResultDto(
                SessionId: existingLog.Id,
                IsDuplicate: true,
                TotalQuestions: existingLog.TotalQuestions,
                CorrectCount: existingLog.CorrectCount,
                AccuracyPercent: accDup,
                XpAwarded: existingLog.XpAwarded,
                CoinsAwarded: existingLog.CoinsAwarded,
                HitDailyPracticeCap: false,
                NewlyResolvedMistakesCount: 0,
                RemainingMistakesCount: remainingDup));
        }

        // 2. Cập nhật Sổ lỗi sai (chỉ tính các ExerciseId thực sự tồn tại trong DB)
        var exerciseIds = request.Answers.Select(a => a.ExerciseId).Distinct().ToList();
        var validExerciseIds = (await _db.Exercises
            .AsNoTracking()
            .Where(e => exerciseIds.Contains(e.Id))
            .Select(e => e.Id)
            .ToListAsync(ct)).ToHashSet();

        var existingMistakes = await _db.UserMistakes
            .Where(m => m.UserId == userId && exerciseIds.Contains(m.ExerciseId))
            .ToDictionaryAsync(m => m.ExerciseId, ct);

        int newlyResolved = 0;
        foreach (var ans in request.Answers)
        {
            if (!validExerciseIds.Contains(ans.ExerciseId)) continue;

            if (!ans.IsCorrect)
            {
                if (existingMistakes.TryGetValue(ans.ExerciseId, out var mistake))
                {
                    mistake.RecordWrong(now);
                }
                else
                {
                    var created = new UserMistake
                    {
                        UserId = userId,
                        ExerciseId = ans.ExerciseId,
                        Skill = ans.Skill,
                        Topic = string.IsNullOrWhiteSpace(ans.Topic) ? "Tổng hợp" : ans.Topic.Trim(),
                        WrongCount = 1,
                        ConsecutiveCorrectCount = 0,
                        IsResolved = false,
                        LastWrongAtUtc = now,
                        LastPracticedAtUtc = now,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _db.UserMistakes.Add(created);
                    existingMistakes[ans.ExerciseId] = created;
                }
            }
            else if (existingMistakes.TryGetValue(ans.ExerciseId, out var mistake) && !mistake.IsResolved)
            {
                mistake.RecordCorrect(now);
                if (mistake.IsResolved)
                {
                    newlyResolved++;
                }
            }
        }

        // 3. Tính thưởng XP & Xu có trần luyện tập riêng (thấp hơn bài lộ trình để chống farm)
        var stats = await _progressService.GetOrCreateStatsAsync(userId, ct);
        var todayLocal = _xpCalculator.ResolveLocalDate(now, stats.TimeZoneId);
        var (xpToday, coinsToday) = await GetTodayPracticeEarningsAsync(userId, stats.TimeZoneId, todayLocal, ct);

        int totalQuestions = request.Answers.Count;
        int correctCount = request.Answers.Count(a => a.IsCorrect);

        var reward = PracticeRewardCalculator.Calculate(
            request.DurationMinutes,
            totalQuestions,
            correctCount,
            xpToday,
            coinsToday);

        StudyStreakResult? streak = null;
        if (reward.XpAwarded > 0)
        {
            stats.TotalXp += reward.XpAwarded;
            streak = await _streakService.RecordStudyAsync(stats, todayLocal, now, ct);

            var activity = await _db.DailyActivities
                .FirstOrDefaultAsync(d => d.UserId == userId && d.ActivityDateLocal == todayLocal, ct);

            if (activity is null)
            {
                activity = new DailyActivity
                {
                    UserId = userId,
                    ActivityDateLocal = todayLocal,
                    XpEarned = reward.XpAwarded,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _db.DailyActivities.Add(activity);
            }
            else
            {
                activity.XpEarned += reward.XpAwarded;
                activity.MarkUpdated(now);
            }
        }

        int coinsCredited = 0;
        if (reward.CoinsAwarded > 0)
        {
            var coinRes = await _economyService.CreditAsync(
                userId,
                CurrencyType.Coin,
                reward.CoinsAwarded,
                WalletTransactionReason.QuestReward,
                idempotencyKey: $"practice_coins:{request.SessionId:N}",
                referenceId: request.SessionId.ToString(),
                note: $"Hoàn thành phiên tự luyện tập ({request.DurationMinutes} phút)",
                enforceDailyCoinCap: true,
                ct: ct);

            if (coinRes.IsSuccess && coinRes.Value is not null)
            {
                coinsCredited = coinRes.Value.Amount;
            }
        }

        _db.PracticeSessionLogs.Add(new PracticeSessionLog
        {
            Id = request.SessionId,
            UserId = userId,
            Mode = request.Mode,
            Skill = request.Skill,
            Topic = request.Topic,
            DurationMinutes = request.DurationMinutes,
            TotalQuestions = totalQuestions,
            CorrectCount = correctCount,
            XpAwarded = reward.XpAwarded,
            CoinsAwarded = coinsCredited,
            CompletedAtUtc = now,
            CreatedAt = now,
            UpdatedAt = now
        });

        await _db.SaveChangesAsync(ct);

        if (streak is not null)
        {
            // Luyện tập có thể là hoạt động đầu tiên trong ngày. Không trao ở đây thì bài học sau đó không còn thấy mốc nữa.
            await _streakService.AwardMilestoneAsync(userId, streak, todayLocal, ct);
        }

        if (totalQuestions > 0)
        {
            await _seasonalEventService.RecordActivityForActiveEventsAsync(userId, practiceSessionsDelta: 1, ct: ct);
        }

        int remainingMistakes = await _db.UserMistakes
            .AsNoTracking()
            .CountAsync(m => m.UserId == userId && !m.IsResolved, ct);

        // Gọi sau cùng vì bên đó mở giao dịch riêng. Một lượt quá ngắn thì không tính là ôn tập
        int energy = totalQuestions >= MinQuestionsForEnergy && correctCount > 0
            ? await _energy.RewardPracticeAsync(userId, request.SessionId, ct)
            : 0;

        return Result<SubmitPracticeResultDto>.Success(new SubmitPracticeResultDto(
            SessionId: request.SessionId,
            IsDuplicate: false,
            TotalQuestions: totalQuestions,
            CorrectCount: correctCount,
            AccuracyPercent: reward.AccuracyPercent,
            XpAwarded: reward.XpAwarded,
            CoinsAwarded: coinsCredited,
            HitDailyPracticeCap: reward.HitDailyPracticeCap,
            NewlyResolvedMistakesCount: newlyResolved,
            RemainingMistakesCount: remainingMistakes,
            EnergyAwarded: energy));
    }

    private async Task<(int XpToday, int CoinsToday)> GetTodayPracticeEarningsAsync(
        Guid userId,
        string timeZoneId,
        DateOnly todayLocal,
        CancellationToken ct)
    {
        var windowStart = _clock.UtcNow.Date.AddHours(-14);
        var logs = await _db.PracticeSessionLogs
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.CompletedAtUtc >= windowStart)
            .Select(p => new { p.CompletedAtUtc, p.XpAwarded, p.CoinsAwarded })
            .ToListAsync(ct);

        var todayLogs = logs.Where(l => _xpCalculator.ResolveLocalDate(l.CompletedAtUtc, timeZoneId) == todayLocal).ToList();
        return (todayLogs.Sum(l => l.XpAwarded), todayLogs.Sum(l => l.CoinsAwarded));
    }

    private async Task<IReadOnlyList<SkillStrengthDto>> ComputeSkillStrengthsAsync(Guid userId, CancellationToken ct)
    {
        var mistakeCounts = await _db.UserMistakes
            .AsNoTracking()
            .Where(m => m.UserId == userId && !m.IsResolved)
            .GroupBy(m => m.Skill)
            .Select(g => new { Skill = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Skill, x => x.Count, ct);

        var sessionStats = await _db.PracticeSessionLogs
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.Skill != null)
            .GroupBy(p => p.Skill!.Value)
            .Select(g => new
            {
                Skill = g.Key,
                Total = g.Sum(x => x.TotalQuestions),
                Correct = g.Sum(x => x.CorrectCount)
            })
            .ToDictionaryAsync(x => x.Skill, ct);

        var samples = Enum.GetValues<SkillType>().Select(skill =>
        {
            sessionStats.TryGetValue(skill, out var s);
            return new SkillHistorySample(
                Skill: skill,
                TotalAnswered: s?.Total ?? 0,
                CorrectAnswered: s?.Correct ?? 0,
                UnresolvedMistakes: mistakeCounts.GetValueOrDefault(skill, 0));
        });

        return PracticeSessionSelector.AnalyzeSkillStrengths(samples);
    }
}
