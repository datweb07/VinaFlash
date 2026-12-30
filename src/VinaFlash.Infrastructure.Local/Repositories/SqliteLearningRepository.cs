using System.Reflection;
using System.Text.Json;
using SQLite;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Persistence.Models;

namespace VinaFlash.Infrastructure.Local.Repositories;

/// <summary>
/// Quản lý cache khóa học offline và hàng đợi tiến độ học tập trên SQLite cục bộ.
/// </summary>
public sealed class SqliteLearningRepository : ILocalLearningRepository
{
    public const string LearnedVocabularyDeckName = "Từ vựng đã học";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly LocalDbContext _dbContext;
    private readonly IDeckRepository _deckRepository;
    private readonly ICardRepository _cardRepository;
    private readonly IXpStreakCalculator _xpCalculator;
    private readonly IDateTimeProvider _clock;

    public SqliteLearningRepository(
        LocalDbContext dbContext,
        IDeckRepository deckRepository,
        ICardRepository cardRepository,
        IXpStreakCalculator xpCalculator,
        IDateTimeProvider clock)
    {
        _dbContext = dbContext;
        _deckRepository = deckRepository;
        _cardRepository = cardRepository;
        _xpCalculator = xpCalculator;
        _clock = clock;
    }

    public async Task EnsureSeededAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);

        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("sample-course-vi.json", StringComparison.OrdinalIgnoreCase));
        if (resourceName is null) return;

        await using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null) return;

        var seed = await JsonSerializer.DeserializeAsync<SeedCourse>(stream, JsonOptions, ct).ConfigureAwait(false);
        if (seed is null) return;

        int existingCourses = await conn.Table<CourseRecord>().CountAsync().ConfigureAwait(false);
        int existingUnits = await conn.Table<UnitRecord>().Where(u => u.CourseId == seed.Id).CountAsync().ConfigureAwait(false);
        if (existingCourses > 0 && existingUnits >= seed.Units.Count && !await HasOldSeedAsync(conn, seed).ConfigureAwait(false))
        {
            return;
        }

        var now = _clock.UtcNow;
        var units = seed.Units.Select(u => new UnitBundleDto(
            u.Id, u.Title, u.Description, u.SortOrder, now,
            u.Lessons.Select(l => new LessonBundleDto(
                l.Id, l.Title, l.Description, l.SortOrder, l.XpReward,
                l.Vocabulary is { Count: > 0 } ? JsonSerializer.Serialize(l.Vocabulary) : null,
                now,
                l.Exercises.Select(e => new ExerciseDto(
                    e.Id, l.Id, Enum.Parse<ExerciseType>(e.Type, true), e.SortOrder,
                    e.Prompt, e.Explanation, e.Payload.GetRawText(), now)).ToList()
            )).ToList()
        )).ToList();

        var bundle = new CourseBundleDto(
            seed.Id, seed.Slug, seed.Title, seed.Description, seed.Level, now, string.Empty, units);

        await SaveCourseBundleAsync(bundle, ct).ConfigureAwait(false);
    }

    private bool _seedCompared;

    /// <summary>
    /// Bài kèm sẵn trong app đã đổi sau khi cập nhật app. Bài tải từ máy chủ có mã phiên bản riêng nên không đụng tới.
    /// Mỗi lần mở app chỉ so một lần.
    /// </summary>
    private async Task<bool> HasOldSeedAsync(SQLiteAsyncConnection conn, SeedCourse seed)
    {
        if (_seedCompared) return false;
        _seedCompared = true;
        if (await conn.FindAsync<CourseRecord>(seed.Id).ConfigureAwait(false) is not { CachedETag: null }) return false;

        var saved = (await conn.Table<ExerciseRecord>().ToListAsync().ConfigureAwait(false)).ToDictionary(e => e.Id);
        return seed.Units.SelectMany(u => u.Lessons).SelectMany(l => l.Exercises).Any(e =>
            !saved.TryGetValue(e.Id, out var row) || row.Prompt != e.Prompt || row.Explanation != e.Explanation || row.PayloadJson != e.Payload.GetRawText());
    }

    public async Task SaveCourseBundleAsync(CourseBundleDto bundle, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);

        await conn.RunInTransactionAsync(tx =>
        {
            tx.InsertOrReplace(new CourseRecord
            {
                Id = bundle.CourseId,
                Slug = bundle.Slug,
                Title = bundle.Title,
                Description = bundle.Description,
                Level = bundle.Level,
                SortOrder = 1,
                CachedETag = string.IsNullOrWhiteSpace(bundle.ETag) ? null : bundle.ETag,
                UpdatedAt = bundle.ServerTimestampUtc
            });

            // Xóa dữ liệu cũ thuộc khóa học này để phản ánh chính xác cấu trúc mới nhất
            var oldUnits = tx.Table<UnitRecord>().Where(u => u.CourseId == bundle.CourseId).ToList();
            foreach (var oldU in oldUnits)
            {
                var oldLessons = tx.Table<LessonRecord>().Where(l => l.UnitId == oldU.Id).ToList();
                foreach (var oldL in oldLessons)
                {
                    tx.Execute("DELETE FROM Exercises WHERE LessonId = ?", oldL.Id);
                }
                tx.Execute("DELETE FROM Lessons WHERE UnitId = ?", oldU.Id);
            }
            tx.Execute("DELETE FROM Units WHERE CourseId = ?", bundle.CourseId);

            foreach (var u in bundle.Units)
            {
                tx.InsertOrReplace(new UnitRecord
                {
                    Id = u.Id,
                    CourseId = bundle.CourseId,
                    Title = u.Title,
                    Description = u.Description,
                    SortOrder = u.SortOrder,
                    UpdatedAt = u.UpdatedAt
                });

                foreach (var l in u.Lessons)
                {
                    tx.InsertOrReplace(new LessonRecord
                    {
                        Id = l.Id,
                        UnitId = u.Id,
                        Title = l.Title,
                        Description = l.Description,
                        SortOrder = l.SortOrder,
                        XpReward = l.XpReward,
                        VocabularyJson = l.VocabularyJson,
                        UpdatedAt = l.UpdatedAt
                    });

                    foreach (var e in l.Exercises)
                    {
                        tx.InsertOrReplace(new ExerciseRecord
                        {
                            Id = e.Id,
                            LessonId = l.Id,
                            Type = (int)e.Type,
                            SortOrder = e.SortOrder,
                            Prompt = e.Prompt,
                            Explanation = e.Explanation,
                            PayloadJson = e.PayloadJson,
                            UpdatedAt = e.UpdatedAt
                        });
                    }
                }
            }
        }).ConfigureAwait(false);
    }

    public async Task<string?> GetCourseETagAsync(Guid courseId, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var course = await conn.FindAsync<CourseRecord>(courseId).ConfigureAwait(false);
        return course?.CachedETag;
    }

    public async Task<IReadOnlyList<CourseSummaryDto>> GetCoursesAsync(CancellationToken ct = default)
    {
        await EnsureSeededAsync(ct).ConfigureAwait(false);
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);

        var courses = await conn.Table<CourseRecord>().OrderBy(c => c.SortOrder).ToListAsync().ConfigureAwait(false);
        var units = await conn.Table<UnitRecord>().ToListAsync().ConfigureAwait(false);
        var lessons = await conn.Table<LessonRecord>().ToListAsync().ConfigureAwait(false);
        var passedLessonIds = (await conn.Table<LessonAttemptRecord>()
            .Where(a => a.IsPassed)
            .ToListAsync().ConfigureAwait(false))
            .Select(a => a.LessonId)
            .ToHashSet();

        return courses.Select(c =>
        {
            var cUnits = units.Where(u => u.CourseId == c.Id).ToList();
            var unitIds = cUnits.Select(u => u.Id).ToHashSet();
            var cLessons = lessons.Where(l => unitIds.Contains(l.UnitId)).ToList();
            int completed = cLessons.Count(l => passedLessonIds.Contains(l.Id));

            return new CourseSummaryDto(
                c.Id, c.Slug, c.Title, c.Description, c.Level, c.SortOrder, c.CoverImageUrl,
                cUnits.Count, cLessons.Count, completed, c.UpdatedAt);
        }).ToList();
    }

    public async Task<CourseDetailDto?> GetCourseDetailAsync(Guid courseId, CancellationToken ct = default)
    {
        await EnsureSeededAsync(ct).ConfigureAwait(false);
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);

        var course = await conn.FindAsync<CourseRecord>(courseId).ConfigureAwait(false);
        if (course is null) return null;

        var units = await conn.Table<UnitRecord>()
            .Where(u => u.CourseId == courseId)
            .OrderBy(u => u.SortOrder)
            .ToListAsync().ConfigureAwait(false);

        var allLessons = await conn.Table<LessonRecord>().ToListAsync().ConfigureAwait(false);
        var allExercises = await conn.Table<ExerciseRecord>().ToListAsync().ConfigureAwait(false);
        var allAttempts = await conn.Table<LessonAttemptRecord>().ToListAsync().ConfigureAwait(false);

        var skipped = (await conn.Table<PlacementSkipRecord>().ToListAsync().ConfigureAwait(false)).Select(s => s.LessonId).ToHashSet();

        var exerciseCounts = allExercises.GroupBy(e => e.LessonId).ToDictionary(g => g.Key, g => g.Count());
        var bestByLesson = allAttempts
            .GroupBy(a => a.LessonId)
            .ToDictionary(
                g => g.Key,
                g => (
                    IsPassed: g.Any(x => x.IsPassed),
                    BestScore: g.Max(x => x.TotalQuestions > 0 ? (int)Math.Round(100.0 * x.CorrectCount / x.TotalQuestions) : 0)
                ));

        bool previousCompleted = true;
        var unitDtos = new List<UnitDto>();

        foreach (var u in units)
        {
            var uLessons = allLessons.Where(l => l.UnitId == u.Id).OrderBy(l => l.SortOrder).ToList();
            var lessonDtos = new List<LessonSummaryDto>();

            foreach (var l in uLessons)
            {
                bestByLesson.TryGetValue(l.Id, out var stat);
                bool isCompleted = stat.IsPassed;
                bool isSkipped = !isCompleted && skipped.Contains(l.Id);
                bool isUnlocked = previousCompleted || isCompleted || isSkipped;

                lessonDtos.Add(new LessonSummaryDto(
                    l.Id, l.UnitId, l.Title, l.Description, l.SortOrder, l.XpReward,
                    exerciseCounts.GetValueOrDefault(l.Id, 0),
                    isCompleted, isUnlocked, stat.BestScore, l.UpdatedAt, isSkipped));

                previousCompleted = isCompleted || isSkipped;
            }

            unitDtos.Add(new UnitDto(u.Id, u.CourseId, u.Title, u.Description, u.SortOrder, lessonDtos, u.UpdatedAt));
        }

        return new CourseDetailDto(
            course.Id, course.Slug, course.Title, course.Description, course.Level,
            course.SortOrder, course.CoverImageUrl, unitDtos, course.UpdatedAt);
    }

    public async Task<LessonDetailDto?> GetLessonDetailAsync(Guid lessonId, CancellationToken ct = default)
    {
        await EnsureSeededAsync(ct).ConfigureAwait(false);
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);

        var lesson = await conn.FindAsync<LessonRecord>(lessonId).ConfigureAwait(false);
        if (lesson is null) return null;

        var exercises = await conn.Table<ExerciseRecord>()
            .Where(e => e.LessonId == lessonId)
            .OrderBy(e => e.SortOrder)
            .ToListAsync().ConfigureAwait(false);

        var vocab = string.IsNullOrWhiteSpace(lesson.VocabularyJson)
            ? new List<VocabularyItemDto>()
            : JsonSerializer.Deserialize<List<VocabularyItemDto>>(lesson.VocabularyJson, JsonOptions) ?? new List<VocabularyItemDto>();

        var exDtos = exercises.Select(e => new ExerciseDto(
            e.Id, e.LessonId, (ExerciseType)e.Type, e.SortOrder, e.Prompt, e.Explanation, e.PayloadJson, e.UpdatedAt)).ToList();

        return new LessonDetailDto(
            lesson.Id, lesson.UnitId, lesson.Title, lesson.Description,
            lesson.SortOrder, lesson.XpReward, vocab, exDtos, lesson.UpdatedAt);
    }

    public async Task<LocalAttemptSaveResult> RecordAttemptLocallyAsync(
        Guid lessonId,
        int totalQuestions,
        int correctCount,
        int wrongCount,
        int durationSeconds,
        CancellationToken ct = default, int spokenCount = 0, int energyWon = 0, IReadOnlyCollection<Guid>? missedExerciseIds = null)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var lesson = await conn.FindAsync<LessonRecord>(lessonId).ConfigureAwait(false);
        int baseXp = lesson?.XpReward ?? 20;

        var now = _clock.UtcNow;
        var stats = await GetOrCreateStatsRecordAsync(conn).ConfigureAwait(false);
        var todayLocal = _xpCalculator.ResolveLocalDate(now, stats.TimeZoneId);
        var todayIso = todayLocal.ToString("yyyy-MM-dd");

        var attemptsForLesson = await conn.Table<LessonAttemptRecord>()
            .Where(a => a.LessonId == lessonId)
            .ToListAsync().ConfigureAwait(false);

        int xpAlreadyEarnedToday = attemptsForLesson
            .Where(a => _xpCalculator.ResolveLocalDate(DateTime.SpecifyKind(a.CompletedAt, DateTimeKind.Utc), stats.TimeZoneId) == todayLocal)
            .Sum(a => a.XpAwarded);

        var xpCalc = _xpCalculator.CalculateLessonXp(baseXp, totalQuestions, correctCount, xpAlreadyEarnedToday);
        var attemptId = Guid.NewGuid();

        await conn.InsertAsync(new LessonAttemptRecord
        {
            Id = attemptId,
            LessonId = lessonId,
            TotalQuestions = totalQuestions,
            CorrectCount = correctCount,
            WrongCount = wrongCount,
            DurationSeconds = Math.Max(1, durationSeconds),
            SpokenCount = spokenCount,
            EnergyWon = energyWon,
            MissedExerciseIds = missedExerciseIds is { Count: > 0 } ? string.Join(',', missedExerciseIds) : null,
            XpAwarded = xpCalc.XpAwarded,
            IsPassed = xpCalc.IsPassed,
            IsSynced = false,
            CompletedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        }).ConfigureAwait(false);

        if (stats.TodayDateLocalIso != todayIso)
        {
            stats.TodayDateLocalIso = todayIso;
            stats.TodayXp = 0;
        }

        if (xpCalc.XpAwarded > 0)
        {
            stats.TotalXp += xpCalc.XpAwarded;
            stats.TodayXp += xpCalc.XpAwarded;

            DateOnly? lastStudy = DateOnly.TryParse(stats.LastStudyDateLocalIso, out var parsed) ? parsed : null;
            var streak = _xpCalculator.UpdateStreakWithFreeze(
                lastStudy, todayLocal, stats.CurrentStreak, stats.LongestStreak, stats.StreakFreezes);
            if (streak.StreakFreezeConsumed) stats.StreakFreezes -= 1;
            stats.CurrentStreak = streak.CurrentStreak;
            stats.LongestStreak = streak.LongestStreak;
            stats.LastStudyDateLocalIso = streak.LastStudyDateLocal.ToString("yyyy-MM-dd");
        }

        stats.UpdatedAt = now;
        await conn.InsertOrReplaceAsync(stats).ConfigureAwait(false);

        var updatedDto = await GetProfileStatsAsync(ct).ConfigureAwait(false);
        return new LocalAttemptSaveResult(attemptId, xpCalc.XpAwarded, xpCalc.IsPassed, xpCalc.AccuracyPercent, updatedDto);
    }

    public async Task<LocalProfileStatsDto> GetProfileStatsAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var stats = await GetOrCreateStatsRecordAsync(conn).ConfigureAwait(false);
        var todayLocal = _xpCalculator.ResolveLocalDate(_clock.UtcNow, stats.TimeZoneId);
        var todayIso = todayLocal.ToString("yyyy-MM-dd");
        int todayXp = stats.TodayDateLocalIso == todayIso ? stats.TodayXp : 0;

        int unsynced = await conn.Table<LessonAttemptRecord>().CountAsync(a => !a.IsSynced).ConfigureAwait(false);
        DateOnly? lastStudy = DateOnly.TryParse(stats.LastStudyDateLocalIso, out var parsed) ? parsed : null;

        int streak = _xpCalculator.GetEffectiveStreak(lastStudy, todayLocal, stats.CurrentStreak, stats.StreakFreezes);
        DateOnly? validThrough = streak > 0 ? lastStudy?.AddDays(stats.StreakFreezes > 0 ? 2 : 1) : null;

        return new LocalProfileStatsDto(
            stats.TotalXp, todayXp, stats.DailyGoalXp, streak,
            stats.LongestStreak, stats.TimeZoneId, lastStudy, unsynced, validThrough);
    }

    public async Task UpdatePreferencesLocallyAsync(int dailyGoalXp, string timeZoneId, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var stats = await GetOrCreateStatsRecordAsync(conn).ConfigureAwait(false);
        stats.DailyGoalXp = dailyGoalXp;
        stats.TimeZoneId = timeZoneId;
        stats.IsGoalPending = true;
        stats.UpdatedAt = _clock.UtcNow;
        await conn.InsertOrReplaceAsync(stats).ConfigureAwait(false);
    }

    public async Task ApplyPlacementAsync(SubmitPlacementRequest result, CancellationToken ct = default)
    {
        var course = await GetCourseDetailAsync(result.CourseId, ct).ConfigureAwait(false);
        if (course is null) return;
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        int count = result.SkipAhead ? PlacementPolicy.LessonsToSkip(result.TotalQuestions, result.CorrectCount) : 0;

        // Chỉ có một khóa trên máy, và lựa chọn mới luôn thay lựa chọn cũ
        await conn.DeleteAllAsync<PlacementSkipRecord>().ConfigureAwait(false);
        foreach (var lesson in course.Units.SelectMany(u => u.Lessons).Take(count))
        {
            await conn.InsertAsync(new PlacementSkipRecord { LessonId = lesson.Id }).ConfigureAwait(false);
        }

        var stats = await GetOrCreateStatsRecordAsync(conn).ConfigureAwait(false);
        stats.PendingPlacementCourseId = result.CourseId.ToString();
        stats.PendingPlacementTotal = result.TotalQuestions;
        stats.PendingPlacementCorrect = result.CorrectCount;
        stats.PendingPlacementRestart = !result.SkipAhead;
        await conn.InsertOrReplaceAsync(stats).ConfigureAwait(false);
    }

    public async Task<SubmitPlacementRequest?> GetPendingPlacementAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var stats = await GetOrCreateStatsRecordAsync(conn).ConfigureAwait(false);
        return Guid.TryParse(stats.PendingPlacementCourseId, out var courseId)
            ? new SubmitPlacementRequest(courseId, stats.PendingPlacementTotal, stats.PendingPlacementCorrect, !stats.PendingPlacementRestart)
            : null;
    }

    public async Task ClearPendingPlacementAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var stats = await GetOrCreateStatsRecordAsync(conn).ConfigureAwait(false);
        stats.PendingPlacementCourseId = null;
        await conn.InsertOrReplaceAsync(stats).ConfigureAwait(false);
    }

    public async Task<UpdateLearningPreferencesRequest?> GetPendingPreferencesAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var stats = await GetOrCreateStatsRecordAsync(conn).ConfigureAwait(false);
        return stats.IsGoalPending ? new UpdateLearningPreferencesRequest(stats.DailyGoalXp, stats.TimeZoneId) : null;
    }

    public async Task ClearPendingPreferencesAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var stats = await GetOrCreateStatsRecordAsync(conn).ConfigureAwait(false);
        if (!stats.IsGoalPending) return;
        stats.IsGoalPending = false;
        await conn.InsertOrReplaceAsync(stats).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<VocabularyItemDto>> GetAllVocabularyAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var lessons = await conn.Table<LessonRecord>().ToListAsync().ConfigureAwait(false);
        var words = new List<VocabularyItemDto>();
        foreach (var lesson in lessons)
        {
            var detail = await GetLessonDetailAsync(lesson.Id, ct).ConfigureAwait(false);
            if (detail is not null) words.AddRange(detail.Vocabulary);
        }

        return words;
    }

    public async Task<IReadOnlyList<DateOnly>> GetStudyDaysAsync(int year, int month, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var stats = await GetOrCreateStatsRecordAsync(conn).ConfigureAwait(false);
        var rows = await conn.Table<LessonAttemptRecord>().Where(a => a.XpAwarded > 0).ToListAsync().ConfigureAwait(false);
        return rows
            .Select(r => _xpCalculator.ResolveLocalDate(DateTime.SpecifyKind(r.CompletedAt, DateTimeKind.Utc), stats.TimeZoneId))
            .Where(d => d.Year == year && d.Month == month)
            .Distinct()
            .ToList();
    }

    public async Task<IReadOnlyList<SyncLessonAttemptDto>> GetUnsyncedAttemptsAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var rows = await conn.Table<LessonAttemptRecord>().Where(a => !a.IsSynced).ToListAsync().ConfigureAwait(false);
        return rows.Select(r => new SyncLessonAttemptDto(
            r.Id, r.LessonId, r.TotalQuestions, r.CorrectCount, r.WrongCount,
            r.DurationSeconds, r.XpAwarded, r.IsPassed,
            DateTime.SpecifyKind(r.CompletedAt, DateTimeKind.Utc),
            DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc),
            DateTime.SpecifyKind(r.UpdatedAt, DateTimeKind.Utc),
            false, r.SpokenCount, EnergyWon: r.EnergyWon,
            MissedExerciseIds: r.MissedExerciseIds?.Split(',').Select(Guid.Parse).ToList())).ToList();
    }

    public async Task MarkAttemptsSyncedAsync(IEnumerable<Guid> attemptIds, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        foreach (var id in attemptIds)
        {
            var row = await conn.FindAsync<LessonAttemptRecord>(id).ConfigureAwait(false);
            if (row is not null)
            {
                row.IsSynced = true;
                await conn.UpdateAsync(row).ConfigureAwait(false);
            }
        }
    }

    public async Task ApplyRemoteAttemptsAsync(IEnumerable<SyncLessonAttemptDto> remoteAttempts, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        foreach (var r in remoteAttempts)
        {
            if (r.Source == LessonAttemptSource.Placement)
            {
                // Lựa chọn trên máy chưa gửi đi thì mới hơn thứ máy chủ đang giữ
                if (await GetPendingPlacementAsync(ct).ConfigureAwait(false) is not null) continue;
                if (r.IsDeleted) await conn.DeleteAsync<PlacementSkipRecord>(r.LessonId).ConfigureAwait(false);
                else await conn.InsertOrReplaceAsync(new PlacementSkipRecord { LessonId = r.LessonId }).ConfigureAwait(false);
                continue;
            }

            await conn.InsertOrReplaceAsync(new LessonAttemptRecord
            {
                Id = r.Id,
                LessonId = r.LessonId,
                TotalQuestions = r.TotalQuestions,
                CorrectCount = r.CorrectCount,
                WrongCount = r.WrongCount,
                DurationSeconds = r.DurationSeconds,
                SpokenCount = r.SpokenCount,
                XpAwarded = r.XpAwarded,
                IsPassed = r.IsPassed,
                IsSynced = true,
                CompletedAt = r.CompletedAt.ToUniversalTime(),
                CreatedAt = r.CreatedAt.ToUniversalTime(),
                UpdatedAt = r.UpdatedAt.ToUniversalTime()
            }).ConfigureAwait(false);
        }

        // Máy chủ bản cũ chưa phân biệt nguồn gốc
        await LocalDbContext.MoveFakeAttemptsAsync(conn).ConfigureAwait(false);
    }

    public async Task ApplyRemoteProfileStatsAsync(SyncUserProfileStatsDto remoteStats, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var stats = await GetOrCreateStatsRecordAsync(conn).ConfigureAwait(false);
        // Máy chủ là nơi chốt XP: điểm tạm tính trên máy có thể cao hơn, giữ số lớn hơn thì hai nơi lệch nhau mãi.
        // Chỉ cộng thêm những lượt học chưa gửi lên.
        var pending = await conn.Table<LessonAttemptRecord>().Where(a => !a.IsSynced).ToListAsync().ConfigureAwait(false);
        stats.TotalXp = remoteStats.TotalXp + pending.Sum(a => a.XpAwarded);
        stats.CurrentStreak = remoteStats.CurrentStreak;
        stats.StreakFreezes = remoteStats.StreakFreezeCount;
        stats.LongestStreak = Math.Max(stats.LongestStreak, remoteStats.LongestStreak);
        if (!stats.IsGoalPending)
        {
            stats.DailyGoalXp = remoteStats.DailyGoalXp;
            stats.TimeZoneId = remoteStats.TimeZoneId;
        }

        stats.LastStudyDateLocalIso = remoteStats.LastStudyDateLocal?.ToString("yyyy-MM-dd");
        stats.UpdatedAt = remoteStats.UpdatedAt.ToUniversalTime();
        await conn.InsertOrReplaceAsync(stats).ConfigureAwait(false);
    }

    public async Task<int> AddVocabularyToLearnedDeckAsync(IEnumerable<VocabularyItemDto> vocabulary, CancellationToken ct = default)
    {
        var vocabList = vocabulary.Where(v => !string.IsNullOrWhiteSpace(v.FrontText) && !string.IsNullOrWhiteSpace(v.BackText)).ToList();
        if (vocabList.Count == 0) return 0;

        var decks = await _deckRepository.GetAllAsync(ct).ConfigureAwait(false);
        var learnedDeck = decks.FirstOrDefault(d => string.Equals(d.Name, LearnedVocabularyDeckName, StringComparison.OrdinalIgnoreCase));

        var now = _clock.UtcNow;
        if (learnedDeck is null)
        {
            learnedDeck = new Deck
            {
                Id = Guid.NewGuid(),
                Name = LearnedVocabularyDeckName,
                Description = "Từ vựng tự động lưu từ các bài học trên lộ trình VinaFlash để ôn khi đến lúc.",
                DailyNewCardLimit = 20,
                CreatedAt = now,
                UpdatedAt = now
            };
            await _deckRepository.AddAsync(learnedDeck, ct).ConfigureAwait(false);
        }

        var existingCards = await _cardRepository.GetByDeckIdAsync(learnedDeck.Id, ct).ConfigureAwait(false);
        var existingFronts = existingCards.Select(c => c.FrontText.Trim().ToLowerInvariant()).ToHashSet();

        int added = 0;
        foreach (var item in vocabList)
        {
            var normalized = item.FrontText.Trim().ToLowerInvariant();
            if (existingFronts.Contains(normalized)) continue;

            await _cardRepository.AddAsync(new Card
            {
                Id = Guid.NewGuid(),
                DeckId = learnedDeck.Id,
                FrontText = item.FrontText.Trim(),
                BackText = item.BackText.Trim(),
                Phonetic = item.Phonetic?.Trim(),
                ExampleSentence = item.ExampleSentence?.Trim(),
                CreatedAt = now,
                UpdatedAt = now
            }, ct).ConfigureAwait(false);

            existingFronts.Add(normalized);
            added++;
        }

        return added;
    }

    private async Task<UserProfileStatsRecord> GetOrCreateStatsRecordAsync(SQLite.SQLiteAsyncConnection conn)
    {
        var existing = await conn.FindAsync<UserProfileStatsRecord>(1).ConfigureAwait(false);
        if (existing is not null) return existing;

        var fresh = new UserProfileStatsRecord
        {
            SingletonId = 1,
            DailyGoalXp = 20,
            TimeZoneId = "Asia/Ho_Chi_Minh",
            UpdatedAt = _clock.UtcNow
        };
        await conn.InsertOrReplaceAsync(fresh).ConfigureAwait(false);
        return fresh;
    }

    private sealed record SeedCourse(Guid Id, string Slug, string Title, string? Description, string Level, int SortOrder, List<SeedUnit> Units);
    private sealed record SeedUnit(Guid Id, string Title, string? Description, int SortOrder, List<SeedLesson> Lessons);
    private sealed record SeedLesson(Guid Id, string Title, string? Description, int SortOrder, int XpReward, List<VocabularyItemDto>? Vocabulary, List<SeedExercise> Exercises);
    private sealed record SeedExercise(Guid Id, string Type, int SortOrder, string Prompt, string? Explanation, JsonElement Payload);
}
