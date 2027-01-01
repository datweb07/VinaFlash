using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/users/{id:guid}/profile/progress")]
public sealed class AdminProgressController(AppDbContext db, IDateTimeProvider clock, IXpStreakCalculator calculator) : ControllerBase
{
    public sealed record Session(Guid Id, string Kind, string Name, int CorrectCount, int TotalQuestions, int XpAwarded,
        bool IsPassed, int DurationSeconds, DateTime CompletedAtUtc, DateTime ReceivedAtUtc, bool IsDeleted);
    public sealed record Day(DateOnly Date, int StoredXp, int ExpectedXp, int StoredLessons, int ExpectedLessons, int CardsReviewed);
    public sealed record Week(Guid Id, string WeekKey, int Tier, int GroupNumber, int StoredXp, int ExpectedXp,
        int? StoredRank, int? ExpectedRank, string StoredOutcome, string ExpectedOutcome, int StoredCoins, int ExpectedCoins,
        int StoredGems, int ExpectedGems, bool RewardClaimed, bool IsDisqualified, bool IsFinalized, bool CanRepair,
        DateTime? StoredLastXpAtUtc, DateTime? ExpectedLastXpAtUtc);
    public sealed record Snapshot(string Version, string TimeZoneId, int StoredTotalXp, int ExpectedTotalXp, int LessonXp,
        int PracticeXp, DateOnly Today, int TodayXp, int ExpectedTodayXp, int SessionCount, int CurrentStreak, int LongestStreak,
        IReadOnlyList<Day> Days, IReadOnlyList<Week> Weeks);
    public sealed record Change(string Kind, Guid? SessionId, int? XpAwarded, string Reason, Guid IdempotencyKey, string Version);
    public sealed record Preview(Snapshot Before, Snapshot After, Session? BeforeSession, Session? AfterSession, bool HasChanges);
    private sealed record State(UserProfileStats? Stats, List<LessonAttempt> Lessons, List<PracticeSessionLog> Practice,
        List<DailyActivity> Activities, List<LeagueMember> Members, Dictionary<Guid, LeagueSeason> Seasons,
        Dictionary<Guid, List<LeagueMember>> Peers, Dictionary<Guid, List<LessonAttempt>> PeerLessons);

    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == id, ct)) return NotFound();
        return Ok(Build(await Load(id, ct)));
    }

    [HttpGet("sessions")]
    public async Task<IActionResult> Sessions(Guid id, string kind = "all", string status = "active", DateOnly? from = null,
        DateOnly? to = null, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (kind is not ("all" or "lesson" or "practice") || status is not ("active" or "all" or "deleted") || from > to)
            return Invalid();
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == id, ct)) return NotFound();
        var lessons = from a in db.LessonAttempts.IgnoreQueryFilters().AsNoTracking()
                      where a.UserId == id
                      join l in db.Lessons.IgnoreQueryFilters().AsNoTracking() on a.LessonId equals l.Id into names
                      from l in names.DefaultIfEmpty()
                      select new
                      {
                          a.Id, Name = l == null ? "" : l.Title, a.CorrectCount, a.TotalQuestions,
                          a.XpAwarded, a.IsPassed, a.DurationSeconds, CompletedAtUtc = a.CompletedAt, ReceivedAtUtc = a.CreatedAt, a.IsDeleted
                      };
        var practice = db.PracticeSessionLogs.IgnoreQueryFilters().AsNoTracking().Where(p => p.UserId == id)
            .Select(p => new
            {
                p.Id, Name = p.Topic ?? "", p.CorrectCount, p.TotalQuestions, p.XpAwarded,
                IsPassed = p.TotalQuestions > 0 && p.CorrectCount * 2 >= p.TotalQuestions,
                DurationSeconds = p.DurationMinutes * 60, p.CompletedAtUtc, ReceivedAtUtc = p.CreatedAt, p.IsDeleted
            });
        if (status != "all")
        {
            var deleted = status == "deleted";
            lessons = lessons.Where(s => s.IsDeleted == deleted);
            practice = practice.Where(s => s.IsDeleted == deleted);
        }
        // A UTC date filter deliberately differs from the local XP day shown in reconciliation.
        if (from is { } first)
        {
            var startUtc = first.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            lessons = lessons.Where(s => s.CompletedAtUtc >= startUtc);
            practice = practice.Where(s => s.CompletedAtUtc >= startUtc);
        }
        if (to is { } last)
        {
            var exclusiveEnd = last == DateOnly.MaxValue ? DateTime.MaxValue : last.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            lessons = lessons.Where(s => s.CompletedAtUtc < exclusiveEnd);
            practice = practice.Where(s => s.CompletedAtUtc < exclusiveEnd);
        }
        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, int.MaxValue / pageSize);
        var skip = (page - 1) * pageSize;
        int total;
        List<Session> rows;
        if (kind == "lesson")
        {
            total = await lessons.CountAsync(ct);
            rows = (await lessons.OrderByDescending(s => s.CompletedAtUtc).ThenBy(s => s.Id).Skip(skip).Take(pageSize).ToListAsync(ct))
                .Select(s => new Session(s.Id, "lesson", s.Name, s.CorrectCount, s.TotalQuestions, s.XpAwarded, s.IsPassed, s.DurationSeconds, s.CompletedAtUtc, s.ReceivedAtUtc, s.IsDeleted))
                .ToList();
        }
        else if (kind == "practice")
        {
            total = await practice.CountAsync(ct);
            rows = (await practice.OrderByDescending(s => s.CompletedAtUtc).ThenBy(s => s.Id).Skip(skip).Take(pageSize).ToListAsync(ct))
                .Select(s => new Session(s.Id, "practice", s.Name, s.CorrectCount, s.TotalQuestions, s.XpAwarded, s.IsPassed, s.DurationSeconds, s.CompletedAtUtc, s.ReceivedAtUtc, s.IsDeleted))
                .ToList();
        }
        else
        {
            total = await lessons.CountAsync(ct) + await practice.CountAsync(ct);
            if (skip >= total)
            {
                rows = [];
            }
            else
            {
                var need = Math.Min(total, skip + pageSize);
                var lessonRows = (await lessons.OrderByDescending(s => s.CompletedAtUtc).ThenBy(s => s.Id).Take(need).ToListAsync(ct))
                    .Select(s => new Session(s.Id, "lesson", s.Name, s.CorrectCount, s.TotalQuestions, s.XpAwarded, s.IsPassed, s.DurationSeconds, s.CompletedAtUtc, s.ReceivedAtUtc, s.IsDeleted));
                var practiceRows = (await practice.OrderByDescending(s => s.CompletedAtUtc).ThenBy(s => s.Id).Take(need).ToListAsync(ct))
                    .Select(s => new Session(s.Id, "practice", s.Name, s.CorrectCount, s.TotalQuestions, s.XpAwarded, s.IsPassed, s.DurationSeconds, s.CompletedAtUtc, s.ReceivedAtUtc, s.IsDeleted));
                rows = lessonRows.Concat(practiceRows)
                    .OrderByDescending(s => s.CompletedAtUtc).ThenBy(s => s.Kind, StringComparer.Ordinal).ThenBy(s => s.Id)
                    .Skip(skip).Take(pageSize).ToList();
            }
        }
        return Ok(new PagedResult<Session>(rows, page, pageSize, total, (int)Math.Ceiling((double)total / pageSize)));
    }

    [HttpPost("preview")]
    public async Task<IActionResult> PreviewChange(Guid id, Change request, CancellationToken ct)
    {
        if (!Valid(request)) return Invalid();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();
        if (await db.UserPrivacyCompliances.AnyAsync(p => p.UserId == id && p.AnonymizedAtUtc != null, ct)) return Problem(title: "PROGRESS_ANONYMIZED", statusCode: 409);
        var state = await Load(id, ct);
        var before = Build(state);
        if (before.Version != request.Version) return Changed();
        if (!Transform(state, request, out var oldSession, out var newSession)) return Invalid();
        var after = Build(state);
        return Ok(new Preview(before, after, oldSession, newSession, HasChanges(before, after, oldSession, newSession)));
    }

    [HttpPost("apply")]
    public async Task<IActionResult> Apply(Guid id, Change request, CancellationToken ct)
    {
        if (!Valid(request)) return Invalid();
        var actor = User.GetUserId();
        var action = request.Kind == "reconcile" ? "USER_XP_RECONCILE" : "USER_XP_CORRECT";
        var reason = request.Reason.Trim();
        var signature = JsonSerializer.Serialize(new { request.Kind, request.SessionId, request.XpAwarded, reason, request.Version });
        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == action && audit.EntityType == "User" && audit.EntityId == id.ToString() && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var original) && original.GetString() == signature) return NoContent();
            }
            return Problem(title: "PROGRESS_KEY_REUSED", statusCode: 409);
        }
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
                if (user is null) return NotFound();
                if (await db.UserPrivacyCompliances.AnyAsync(p => p.UserId == id && p.AnonymizedAtUtc != null, ct)) return Problem(title: "PROGRESS_ANONYMIZED", statusCode: 409);
                var state = await Load(id, ct);
                var before = Build(state);
                if (before.Version != request.Version) return await Replay() ?? Changed();
                if (!Transform(state, request, out var oldSession, out var newSession)) return Invalid();
                var after = Build(state);
                if (!HasChanges(before, after, oldSession, newSession)) return Problem(title: "PROGRESS_UNCHANGED", statusCode: 400);
                var now = clock.UtcNow;
                if (newSession is not null)
                {
                    if (newSession.Kind == "lesson") state.Lessons.Single(s => s.Id == newSession.Id).MarkUpdated(now);
                    else state.Practice.Single(s => s.Id == newSession.Id).MarkUpdated(now);
                }
                var stats = state.Stats;
                if (stats is null)
                {
                    stats = new UserProfileStats { UserId = id, CreatedAt = now };
                    db.UserProfileStats.Add(stats);
                }
                stats.TotalXp = after.ExpectedTotalXp;
                stats.MarkUpdated(now);
                foreach (var day in after.Days.Where(d => d.StoredXp != d.ExpectedXp || d.StoredLessons != d.ExpectedLessons))
                {
                    var activity = state.Activities.SingleOrDefault(d => d.ActivityDateLocal == day.Date);
                    if (activity is null)
                    {
                        activity = new DailyActivity { UserId = id, ActivityDateLocal = day.Date, CreatedAt = now };
                        db.DailyActivities.Add(activity);
                    }
                    activity.XpEarned = day.ExpectedXp;
                    activity.LessonsCompleted = day.ExpectedLessons;
                    activity.MarkUpdated(now);
                }
                foreach (var week in after.Weeks.Where(w => w.CanRepair))
                {
                    var member = state.Members.Single(m => m.Id == week.Id);
                    member.WeeklyXp = week.ExpectedXp;
                    member.LastXpEarnedAtUtc = week.ExpectedLastXpAtUtc;
                    member.MarkUpdated(now);
                }
                var daySummaries = after.Days.Where(d => d.StoredXp != d.ExpectedXp || d.StoredLessons != d.ExpectedLessons)
                    .Select(d => $"{d.Date:yyyy-MM-dd}: {d.StoredXp} -> {d.ExpectedXp} XP; {d.StoredLessons} -> {d.ExpectedLessons}").ToList();
                var weekSummaries = after.Weeks.Where(w => w.CanRepair)
                    .Select(w => $"{w.WeekKey}: {w.StoredXp} -> {w.ExpectedXp} XP").ToList();
                db.AuditLogs.Add(new AuditLog
                {
                    Id = request.IdempotencyKey, ActorUserId = actor, Action = action, EntityType = "User", EntityId = id.ToString(),
                    CreatedAt = now, UpdatedAt = now, IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    MetadataJson = JsonSerializer.Serialize(new
                    {
                        request = signature, reason, sourceKind = request.Kind, sessionId = request.SessionId, timeZoneId = before.TimeZoneId,
                        before = new { totalXp = before.StoredTotalXp, xpAwarded = oldSession?.XpAwarded },
                        after = new { totalXp = after.ExpectedTotalXp, xpAwarded = newSession?.XpAwarded },
                        dayChanges = after.Days.Where(d => d.StoredXp != d.ExpectedXp || d.StoredLessons != d.ExpectedLessons),
                        weekChanges = after.Weeks.Where(w => w.StoredXp != w.ExpectedXp || w.StoredRank != w.ExpectedRank || w.StoredOutcome != w.ExpectedOutcome),
                        reconciledDays = daySummaries.Count == 0 ? null : daySummaries,
                        reconciledWeeks = weekSummaries.Count == 0 ? null : weekSummaries,
                        beforeSession = oldSession, afterSession = newSession
                    })
                });
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return NoContent();
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                return await Replay() ?? Changed();
            }
        });
    }

    private static bool IsConflict(Exception ex) => ex is DbUpdateConcurrencyException ||
        ex is Npgsql.PostgresException { SqlState: "40001" or "40P01" } ||
        ex is DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: "23505" } } ||
        ex is System.Data.Common.DbException { ErrorCode: 5 or 6 } ||
        ex is DbUpdateException update && (update.InnerException?.Message.Contains("UNIQUE constraint failed:", StringComparison.Ordinal) == true ||
            update.InnerException is System.Data.Common.DbException { ErrorCode: 5 or 6 });

    private static bool Valid(Change r) => r.IdempotencyKey != Guid.Empty && !string.IsNullOrWhiteSpace(r.Version) &&
        r.Reason?.Trim().Length is >= 5 and <= 300 && (r.Kind == "reconcile" ? r.SessionId is null && r.XpAwarded is null :
            r.Kind is "lesson" or "practice" && r.SessionId is not null && r.XpAwarded is >= 0 and <= 10000);
    private IActionResult Invalid() => Problem(title: "INVALID_PROGRESS_CHANGE", detail: "Chọn lượt học, XP từ 0 đến 10000, lý do 5 đến 300 ký tự và phiên bản hiện tại.", statusCode: 400);
    private IActionResult Changed() => Problem(title: "PROGRESS_CHANGED", detail: "Tiến độ hoặc giải đấu vừa thay đổi. Tải lại và xem trước tác động.", statusCode: 409);

    private async Task<State> Load(Guid id, CancellationToken ct)
    {
        var stats = await db.UserProfileStats.FirstOrDefaultAsync(s => s.UserId == id, ct);
        var lessons = await db.LessonAttempts.Where(s => s.UserId == id).OrderBy(s => s.Id).ToListAsync(ct);
        var practice = await db.PracticeSessionLogs.Where(s => s.UserId == id).OrderBy(s => s.Id).ToListAsync(ct);
        var activities = await db.DailyActivities.Where(d => d.UserId == id).OrderBy(d => d.ActivityDateLocal).ToListAsync(ct);
        var members = await db.LeagueMembers.Include(m => m.Group).ThenInclude(g => g!.Season)
            .Where(m => m.UserId == id).OrderBy(m => m.Id).ToListAsync(ct);
        var seasons = members.Where(m => m.Group?.Season is not null).Select(m => m.Group!.Season!).DistinctBy(s => s.Id).ToDictionary(s => s.Id);
        var peers = new Dictionary<Guid, List<LeagueMember>>();
        var peerLessons = new Dictionary<Guid, List<LessonAttempt>>();
        foreach (var member in members.Where(m => seasons.ContainsKey(m.LeagueSeasonId)))
        {
            var group = await db.LeagueMembers.Where(m => m.LeagueGroupId == member.LeagueGroupId).OrderBy(m => m.Id).ToListAsync(ct);
            peers[member.LeagueGroupId] = group;
            var ids = group.Select(m => m.UserId).ToList();
            var season = seasons[member.LeagueSeasonId];
            peerLessons[member.LeagueGroupId] = await db.LessonAttempts.Where(a => ids.Contains(a.UserId) && a.CreatedAt >= season.StartsAtUtc && a.CreatedAt < season.EndsAtUtc)
                .OrderBy(a => a.Id).ToListAsync(ct);
        }
        return new(stats, lessons, practice, activities, members, seasons, peers, peerLessons);
    }

    private Snapshot Build(State state)
    {
        var zone = state.Stats?.TimeZoneId ?? UserProfileStats.DefaultTimeZoneId;
        var dates = state.Lessons.Select(a => (Date: calculator.ResolveLocalDate(a.CompletedAt, zone), Xp: (long)a.XpAwarded, Lessons: a.IsPassed ? 1 : 0))
            .Concat(state.Practice.Select(p => (Date: calculator.ResolveLocalDate(p.CompletedAtUtc, zone), Xp: (long)p.XpAwarded, Lessons: 0)))
            .GroupBy(a => a.Date).ToDictionary(g => g.Key, g => (Xp: checked((int)g.Sum(a => a.Xp)), Lessons: g.Sum(a => a.Lessons)));
        var days = dates.Keys.Union(state.Activities.Select(d => d.ActivityDateLocal)).OrderDescending().Select(date =>
        {
            var stored = state.Activities.SingleOrDefault(d => d.ActivityDateLocal == date);
            var expected = dates.GetValueOrDefault(date);
            return new Day(date, stored?.XpEarned ?? 0, expected.Xp, stored?.LessonsCompleted ?? 0, expected.Lessons, stored?.CardsReviewed ?? 0);
        }).ToList();
        var weeks = state.Members.Where(m => state.Seasons.ContainsKey(m.LeagueSeasonId)).Select(member =>
        {
            var season = state.Seasons[member.LeagueSeasonId];
            var sources = state.PeerLessons[member.LeagueGroupId];
            var inputs = state.Peers[member.LeagueGroupId].Select(peer =>
            {
                var rows = sources.Where(a => a.UserId == peer.UserId && a.XpAwarded > 0).ToList();
                return new LeagueRulesEngine.MemberStandingInput(peer.Id, peer.UserId, checked((int)rows.Sum(a => (long)a.XpAwarded)),
                    rows.Count == 0 ? null : rows.Max(a => a.CreatedAt), peer.CreatedAt, peer.IsDisqualified);
            }).ToList();
            var input = inputs.Single(i => i.MemberId == member.Id);
            var result = LeagueRulesEngine.SettleGroup(member.Tier, inputs).Single(r => r.MemberId == member.Id);
            return new Week(member.Id, season.WeekKey, (int)member.Tier, member.Group!.GroupNumber, member.WeeklyXp, input.WeeklyXp,
                member.FinalRank, result.FinalRank, member.Outcome.ToString(), result.Outcome.ToString(), member.RewardCoins, result.RewardCoins,
                member.RewardGems, result.RewardGems, member.RewardClaimed, member.IsDisqualified, season.IsFinalized,
                !season.IsFinalized && !member.RewardClaimed && (member.WeeklyXp != input.WeeklyXp || member.LastXpEarnedAtUtc != input.LastXpEarnedAtUtc),
                member.LastXpEarnedAtUtc, input.LastXpEarnedAtUtc);
        }).OrderByDescending(w => w.WeekKey).ToList();
        var lessonXp = checked((int)state.Lessons.Sum(a => (long)a.XpAwarded));
        var practiceXp = checked((int)state.Practice.Sum(p => (long)p.XpAwarded));
        var today = calculator.ResolveLocalDate(clock.UtcNow, zone);
        var todayRow = days.SingleOrDefault(d => d.Date == today);
        var versionData = JsonSerializer.Serialize(new
        {
            stats = state.Stats is null ? null : new { state.Stats.Id, state.Stats.TotalXp, state.Stats.TimeZoneId, state.Stats.UpdatedAt },
            lessons = state.Lessons.Select(a => new { a.Id, a.XpAwarded, a.IsPassed, a.CompletedAt, a.CreatedAt, a.UpdatedAt }),
            practice = state.Practice.Select(p => new { p.Id, p.XpAwarded, p.CompletedAtUtc, p.UpdatedAt }),
            activities = state.Activities.Select(d => new { d.Id, d.XpEarned, d.LessonsCompleted, d.CardsReviewed, d.ActivityDateLocal, d.UpdatedAt }),
            seasons = state.Seasons.Values.OrderBy(s => s.Id).Select(s => new { s.Id, s.IsFinalized, s.UpdatedAt }),
            peers = state.Peers.OrderBy(p => p.Key).Select(p => p.Value.Select(m => new { m.Id, m.WeeklyXp, m.LastXpEarnedAtUtc, m.IsDisqualified, m.RewardClaimed, m.UpdatedAt })),
            sources = state.PeerLessons.OrderBy(p => p.Key).Select(p => p.Value.Select(a => new { a.Id, a.XpAwarded, a.CreatedAt, a.UpdatedAt }))
        });
        var version = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(versionData)));
        return new Snapshot(version, zone, state.Stats?.TotalXp ?? 0, checked(lessonXp + practiceXp), lessonXp, practiceXp, today,
            todayRow?.StoredXp ?? 0, todayRow?.ExpectedXp ?? 0, state.Lessons.Count + state.Practice.Count,
            state.Stats?.CurrentStreak ?? 0, state.Stats?.LongestStreak ?? 0, days, weeks);
    }

    private static bool Transform(State state, Change change, out Session? before, out Session? after)
    {
        before = after = null;
        if (change.Kind == "reconcile") return true;
        if (change.Kind == "lesson")
        {
            var row = state.Lessons.SingleOrDefault(s => s.Id == change.SessionId);
            if (row is null) return false;
            before = new Session(row.Id, "lesson", "", row.CorrectCount, row.TotalQuestions, row.XpAwarded, row.IsPassed,
                row.DurationSeconds, row.CompletedAt, row.CreatedAt, false);
            row.XpAwarded = change.XpAwarded!.Value;
        }
        else
        {
            var row = state.Practice.SingleOrDefault(s => s.Id == change.SessionId);
            if (row is null) return false;
            before = new Session(row.Id, "practice", row.Topic ?? "", row.CorrectCount, row.TotalQuestions, row.XpAwarded,
                row.TotalQuestions > 0 && row.CorrectCount * 2 >= row.TotalQuestions, row.DurationMinutes * 60, row.CompletedAtUtc, row.CreatedAt, false);
            row.XpAwarded = change.XpAwarded!.Value;
        }
        after = before with { XpAwarded = change.XpAwarded!.Value };
        return true;
    }

    private static bool HasChanges(Snapshot before, Snapshot after, Session? oldSession, Session? newSession) =>
        oldSession?.XpAwarded != newSession?.XpAwarded || before.StoredTotalXp != after.ExpectedTotalXp ||
        after.Days.Any(d => d.StoredXp != d.ExpectedXp || d.StoredLessons != d.ExpectedLessons) || after.Weeks.Any(w => w.CanRepair);
}
