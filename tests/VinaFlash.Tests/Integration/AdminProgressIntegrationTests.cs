using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class AdminProgressIntegrationTests : IClassFixture<TimedAccountLockApiFactory>
{
    private readonly TimedAccountLockApiFactory _factory;
    private const string Reason = "Support XP reconciliation after bug report";
    private static string Path(Guid id) => $"/api/admin/users/{id}/profile/progress";
    private static AdminProgressController.Change Change(string kind, string version, Guid? sessionId = null, int? xp = null,
        Guid? key = null, string reason = Reason) => new(kind, sessionId, xp, reason, key ?? Guid.NewGuid(), version);

    public AdminProgressIntegrationTests(TimedAccountLockApiFactory factory)
    {
        _factory = factory;
        _factory.Clock.UtcNow = new DateTime(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    }

    private async Task<AdminProgressController.Snapshot> Snapshot(TestAccount admin, Guid userId) =>
        (await admin.Client.GetFromJsonAsync<AdminProgressController.Snapshot>(Path(userId)))!;

    private async Task<Guid> EnsureLessonAsync(string title) => await _factory.WithDbAsync(async db =>
    {
        var course = new Course { Title = "Progress Test Course", Slug = $"progress-{Guid.NewGuid():N}"[..24], Description = "Test", Level = "A1", SortOrder = 1 };
        var unit = new VinaFlash.Domain.Entities.Unit { CourseId = course.Id, Title = "Unit 1", Description = "Test", SortOrder = 1 };
        var lesson = new Lesson { UnitId = unit.Id, Title = title, Description = "Test", SortOrder = 1 };
        db.Courses.Add(course);
        db.Units.Add(unit);
        db.Lessons.Add(lesson);
        await db.SaveChangesAsync();
        return lesson.Id;
    });

    [Fact]
    public async Task AllEndpoints_RejectNonAdminsAnonymousAndMissingUsers()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        foreach (var client in new[] { user.Client, _factory.CreateClient() })
        {
            var expected = client == user.Client ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
            (await client.GetAsync(Path(user.Id))).StatusCode.Should().Be(expected);
            (await client.GetAsync($"{Path(user.Id)}/sessions")).StatusCode.Should().Be(expected);
            (await client.PostAsJsonAsync($"{Path(user.Id)}/preview", Change("reconcile", "v1"))).StatusCode.Should().Be(expected);
            (await client.PostAsJsonAsync($"{Path(user.Id)}/apply", Change("reconcile", "v1"))).StatusCode.Should().Be(expected);
        }

        var missing = Guid.NewGuid();
        (await admin.Client.GetAsync(Path(missing))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.GetAsync($"{Path(missing)}/sessions")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.PostAsJsonAsync($"{Path(missing)}/preview", Change("reconcile", "v1"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.Client.PostAsJsonAsync($"{Path(missing)}/apply", Change("reconcile", "v1"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ReadOnlySnapshot_AndSessionsFilteringPaginationWorkCorrectly()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var lessonId = await EnsureLessonAsync("Greetings 101");
        var day1 = new DateTime(2026, 12, 30, 8, 0, 0, DateTimeKind.Utc);
        var day2 = new DateTime(2027, 1, 1, 8, 0, 0, DateTimeKind.Utc);

        await _factory.WithDbAsync(async db =>
        {
            db.LessonAttempts.AddRange(
                new LessonAttempt { UserId = user.Id, LessonId = lessonId, CorrectCount = 8, TotalQuestions = 10, XpAwarded = 40, IsPassed = true, DurationSeconds = 95, CompletedAt = day1, CreatedAt = day1, UpdatedAt = day1 },
                new LessonAttempt { UserId = user.Id, LessonId = lessonId, CorrectCount = 3, TotalQuestions = 10, XpAwarded = 15, IsPassed = false, DurationSeconds = 40, CompletedAt = day2, CreatedAt = day2, UpdatedAt = day2, IsDeleted = true }
            );
            db.PracticeSessionLogs.Add(new PracticeSessionLog
            {
                UserId = user.Id, Mode = default, Topic = "Travel", DurationMinutes = 3,
                TotalQuestions = 10, CorrectCount = 7, XpAwarded = 25, CompletedAtUtc = day2, CreatedAt = day2, UpdatedAt = day2
            });
            return await db.SaveChangesAsync();
        });

        var snap = await Snapshot(admin, user.Id);
        snap.StoredTotalXp.Should().Be(0);
        snap.ExpectedTotalXp.Should().Be(65);
        snap.LessonXp.Should().Be(40);
        snap.PracticeXp.Should().Be(25);
        snap.SessionCount.Should().Be(2);

        // Read must remain strictly read-only
        await _factory.WithDbAsync(async db =>
        {
            (await db.UserProfileStats.AnyAsync(s => s.UserId == user.Id)).Should().BeFalse();
            (await db.DailyActivities.AnyAsync(d => d.UserId == user.Id)).Should().BeFalse();
            (await db.AuditLogs.AnyAsync(a => a.EntityId == user.Id.ToString())).Should().BeFalse();
            return 0;
        });

        var active = await admin.Client.GetFromJsonAsync<PagedResult<AdminProgressController.Session>>($"{Path(user.Id)}/sessions?kind=all&status=active");
        active!.TotalCount.Should().Be(2);
        active.Items.Should().Contain(s => s.Kind == "lesson" && s.Name == "Greetings 101" && s.XpAwarded == 40);
        active.Items.Should().Contain(s => s.Kind == "practice" && s.Name == "Travel" && s.XpAwarded == 25);

        var deleted = await admin.Client.GetFromJsonAsync<PagedResult<AdminProgressController.Session>>($"{Path(user.Id)}/sessions?kind=lesson&status=deleted");
        deleted!.TotalCount.Should().Be(1);
        deleted.Items.Single().IsDeleted.Should().BeTrue();

        var filteredDate = await admin.Client.GetFromJsonAsync<PagedResult<AdminProgressController.Session>>($"{Path(user.Id)}/sessions?from=2027-01-01&to=2027-01-01&status=all");
        filteredDate!.TotalCount.Should().Be(2);

        (await admin.Client.GetAsync($"{Path(user.Id)}/sessions?kind=invalid")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.GetAsync($"{Path(user.Id)}/sessions?from=2027-01-02&to=2027-01-01")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task LessonXpAdjustment_PreviewsReconcilesOpenLeague_PreservesWalletAndStreak_AndIsIdempotent()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var peer = await _factory.CreateAccountAsync();
        var lessonId = await EnsureLessonAsync("Family & Friends");

        var weekStart = new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);
        var weekEnd = new DateTime(2027, 1, 4, 0, 0, 0, DateTimeKind.Utc);
        var studyUtc = new DateTime(2027, 1, 1, 3, 0, 0, DateTimeKind.Utc); // 2027-01-01 10:00 Asia/Ho_Chi_Minh
        var peerUtc = new DateTime(2027, 1, 1, 2, 0, 0, DateTimeKind.Utc);
        var localDay = new DateOnly(2027, 1, 1);
        Guid attemptId = Guid.Empty, practiceId = Guid.Empty, openMemberId = Guid.Empty;

        await _factory.WithDbAsync(async db =>
        {
            var attempt = new LessonAttempt
            {
                UserId = user.Id, LessonId = lessonId, CorrectCount = 9, TotalQuestions = 10,
                XpAwarded = 50, IsPassed = true, DurationSeconds = 120, CompletedAt = studyUtc, CreatedAt = studyUtc, UpdatedAt = studyUtc
            };
            var practice = new PracticeSessionLog
            {
                UserId = user.Id, Mode = default, Topic = "Daily", DurationMinutes = 4,
                TotalQuestions = 10, CorrectCount = 8, XpAwarded = 20, CompletedAtUtc = studyUtc, CreatedAt = studyUtc, UpdatedAt = studyUtc
            };
            var peerAttempt = new LessonAttempt
            {
                UserId = peer.Id, LessonId = lessonId, CorrectCount = 10, TotalQuestions = 10,
                XpAwarded = 60, IsPassed = true, DurationSeconds = 100, CompletedAt = peerUtc, CreatedAt = peerUtc, UpdatedAt = peerUtc
            };
            attemptId = attempt.Id;
            practiceId = practice.Id;
            db.LessonAttempts.AddRange(attempt, peerAttempt);
            db.PracticeSessionLogs.Add(practice);

            db.UserProfileStats.Add(new UserProfileStats
            {
                UserId = user.Id, TotalXp = 999, CurrentStreak = 5, LongestStreak = 12,
                TimeZoneId = "Asia/Ho_Chi_Minh", CreatedAt = studyUtc, UpdatedAt = studyUtc
            });
            db.DailyActivities.Add(new DailyActivity
            {
                UserId = user.Id, ActivityDateLocal = localDay, XpEarned = 10, LessonsCompleted = 0,
                CardsReviewed = 17, CreatedAt = studyUtc, UpdatedAt = studyUtc
            });
            db.Wallets.Add(new Wallet { UserId = user.Id, Coins = 250, Gems = 15, CreatedAt = studyUtc, UpdatedAt = studyUtc });

            var season = new LeagueSeason { WeekKey = $"2027-W01-{Guid.NewGuid():N}"[..16], StartsAtUtc = weekStart, EndsAtUtc = weekEnd, IsFinalized = false };
            var group = new LeagueGroup { LeagueSeasonId = season.Id, Tier = LeagueTier.Bronze, GroupNumber = 1 };
            var member = new LeagueMember { LeagueSeasonId = season.Id, LeagueGroupId = group.Id, UserId = user.Id, Tier = LeagueTier.Bronze, WeeklyXp = 10, CreatedAt = weekStart, UpdatedAt = weekStart };
            var peerMember = new LeagueMember { LeagueSeasonId = season.Id, LeagueGroupId = group.Id, UserId = peer.Id, Tier = LeagueTier.Bronze, WeeklyXp = 60, LastXpEarnedAtUtc = peerUtc, CreatedAt = weekStart, UpdatedAt = weekStart };
            openMemberId = member.Id;
            db.LeagueSeasons.Add(season);
            db.LeagueGroups.Add(group);
            db.LeagueMembers.AddRange(member, peerMember);
            return await db.SaveChangesAsync();
        });

        var beforeSnap = await Snapshot(admin, user.Id);
        var key = Guid.NewGuid();
        var req = Change("lesson", beforeSnap.Version, attemptId, 80, key);

        // 1. Preview must calculate impact without mutating DB
        var previewRes = await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/preview", req);
        previewRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var preview = (await previewRes.Content.ReadFromJsonAsync<AdminProgressController.Preview>())!;
        preview.HasChanges.Should().BeTrue();
        preview.Before.StoredTotalXp.Should().Be(999);
        preview.After.ExpectedTotalXp.Should().Be(100);
        preview.BeforeSession!.XpAwarded.Should().Be(50);
        preview.AfterSession!.XpAwarded.Should().Be(80);
        var openWeekPreview = preview.After.Weeks.Single(w => w.Id == openMemberId);
        openWeekPreview.StoredXp.Should().Be(10);
        openWeekPreview.ExpectedXp.Should().Be(80);
        openWeekPreview.ExpectedRank.Should().Be(1);
        openWeekPreview.CanRepair.Should().BeTrue();

        await _factory.WithDbAsync(async db =>
        {
            (await db.LessonAttempts.SingleAsync(a => a.Id == attemptId)).XpAwarded.Should().Be(50);
            (await db.UserProfileStats.SingleAsync(s => s.UserId == user.Id)).TotalXp.Should().Be(999);
            return 0;
        });

        // 2. Apply & replay idempotency
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/apply", req)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/apply", req)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Reusing same key with different payload -> 409 PROGRESS_KEY_REUSED
        var conflictKey = await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/apply", Change("lesson", beforeSnap.Version, attemptId, 90, key));
        conflictKey.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await conflictKey.Content.ReadAsStringAsync()).Should().Contain("PROGRESS_KEY_REUSED");

        // Stale version -> 409 PROGRESS_CHANGED
        var stale = await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/apply", Change("lesson", beforeSnap.Version, attemptId, 90));
        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await stale.Content.ReadAsStringAsync()).Should().Contain("PROGRESS_CHANGED");

        // 3. Verify DB updates and preserved invariants
        await _factory.WithDbAsync(async db =>
        {
            (await db.LessonAttempts.SingleAsync(a => a.Id == attemptId)).XpAwarded.Should().Be(80);
            var stats = await db.UserProfileStats.SingleAsync(s => s.UserId == user.Id);
            stats.TotalXp.Should().Be(100);
            stats.CurrentStreak.Should().Be(5);
            stats.LongestStreak.Should().Be(12);

            var day = await db.DailyActivities.SingleAsync(d => d.UserId == user.Id && d.ActivityDateLocal == localDay);
            day.XpEarned.Should().Be(100);
            day.LessonsCompleted.Should().Be(1);
            day.CardsReviewed.Should().Be(17);

            var wallet = await db.Wallets.SingleAsync(w => w.UserId == user.Id);
            wallet.Coins.Should().Be(250);
            wallet.Gems.Should().Be(15);

            var member = await db.LeagueMembers.SingleAsync(m => m.Id == openMemberId);
            member.WeeklyXp.Should().Be(80);
            member.LastXpEarnedAtUtc.Should().Be(studyUtc);

            var audit = await db.AuditLogs.SingleAsync(a => a.Id == key);
            audit.Action.Should().Be("USER_XP_CORRECT");
            audit.ActorUserId.Should().Be(admin.Id);
            audit.EntityId.Should().Be(user.Id.ToString());
            using var meta = JsonDocument.Parse(audit.MetadataJson!);
            meta.RootElement.GetProperty("before").GetProperty("totalXp").GetInt32().Should().Be(999);
            meta.RootElement.GetProperty("after").GetProperty("totalXp").GetInt32().Should().Be(100);
            meta.RootElement.GetProperty("reconciledDays").GetArrayLength().Should().Be(1);
            meta.RootElement.GetProperty("reconciledWeeks").GetArrayLength().Should().Be(1);
            return 0;
        });

        // 4. Practice XP adjustment updates daily/total XP but NOT league WeeklyXp
        var afterLesson = await Snapshot(admin, user.Id);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/apply", Change("practice", afterLesson.Version, practiceId, 45)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        await _factory.WithDbAsync(async db =>
        {
            (await db.UserProfileStats.SingleAsync(s => s.UserId == user.Id)).TotalXp.Should().Be(125);
            (await db.DailyActivities.SingleAsync(d => d.UserId == user.Id && d.ActivityDateLocal == localDay)).XpEarned.Should().Be(125);
            (await db.LeagueMembers.SingleAsync(m => m.Id == openMemberId)).WeeklyXp.Should().Be(80);
            return 0;
        });

        // 5. Reconcile when already matched -> 400 PROGRESS_UNCHANGED
        var matched = await Snapshot(admin, user.Id);
        var unchanged = await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/apply", Change("reconcile", matched.Version));
        unchanged.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await unchanged.Content.ReadAsStringAsync()).Should().Contain("PROGRESS_UNCHANGED");
    }

    [Fact]
    public async Task FinalizedLeagueWeek_RemainsFrozen_WhileTotalAndDailyXpUpdate()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var lessonId = await EnsureLessonAsync("Past Week Lesson");
        var weekStart = new DateTime(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);
        var weekEnd = new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);
        var studyUtc = new DateTime(2026, 12, 23, 5, 0, 0, DateTimeKind.Utc);
        Guid attemptId = Guid.Empty, finalizedMemberId = Guid.Empty;

        await _factory.WithDbAsync(async db =>
        {
            var attempt = new LessonAttempt
            {
                UserId = user.Id, LessonId = lessonId, CorrectCount = 10, TotalQuestions = 10,
                XpAwarded = 50, IsPassed = true, DurationSeconds = 80, CompletedAt = studyUtc, CreatedAt = studyUtc, UpdatedAt = studyUtc
            };
            attemptId = attempt.Id;
            db.LessonAttempts.Add(attempt);
            db.UserProfileStats.Add(new UserProfileStats { UserId = user.Id, TotalXp = 50, CreatedAt = studyUtc, UpdatedAt = studyUtc });
            db.DailyActivities.Add(new DailyActivity { UserId = user.Id, ActivityDateLocal = new DateOnly(2026, 12, 23), XpEarned = 50, LessonsCompleted = 1, CreatedAt = studyUtc, UpdatedAt = studyUtc });

            var season = new LeagueSeason { WeekKey = $"2026-W52-{Guid.NewGuid():N}"[..16], StartsAtUtc = weekStart, EndsAtUtc = weekEnd, IsFinalized = true, FinalizedAtUtc = weekEnd };
            var group = new LeagueGroup { LeagueSeasonId = season.Id, Tier = LeagueTier.Silver, GroupNumber = 1 };
            var member = new LeagueMember
            {
                LeagueSeasonId = season.Id, LeagueGroupId = group.Id, UserId = user.Id, Tier = LeagueTier.Silver,
                WeeklyXp = 50, LastXpEarnedAtUtc = studyUtc, FinalRank = 2, Outcome = LeagueOutcome.Stayed,
                RewardCoins = 10, RewardGems = 0, RewardClaimed = true, RewardClaimedAtUtc = weekEnd, CreatedAt = weekStart, UpdatedAt = weekEnd
            };
            finalizedMemberId = member.Id;
            db.LeagueSeasons.Add(season);
            db.LeagueGroups.Add(group);
            db.LeagueMembers.Add(member);
            return await db.SaveChangesAsync();
        });

        var snap = await Snapshot(admin, user.Id);
        var req = Change("lesson", snap.Version, attemptId, 200);
        var preview = (await (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/preview", req)).Content.ReadFromJsonAsync<AdminProgressController.Preview>())!;
        var frozenWeek = preview.After.Weeks.Single(w => w.Id == finalizedMemberId);
        frozenWeek.IsFinalized.Should().BeTrue();
        frozenWeek.CanRepair.Should().BeFalse();
        frozenWeek.StoredXp.Should().Be(50);
        frozenWeek.ExpectedXp.Should().Be(200);

        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/apply", req)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await _factory.WithDbAsync(async db =>
        {
            (await db.UserProfileStats.SingleAsync(s => s.UserId == user.Id)).TotalXp.Should().Be(200);
            var member = await db.LeagueMembers.SingleAsync(m => m.Id == finalizedMemberId);
            member.WeeklyXp.Should().Be(50);
            member.FinalRank.Should().Be(2);
            member.Outcome.Should().Be(LeagueOutcome.Stayed);
            member.RewardCoins.Should().Be(10);
            member.RewardGems.Should().Be(0);
            member.RewardClaimed.Should().BeTrue();
            return 0;
        });
    }

    [Fact]
    public async Task AnonymizedUser_AndInvalidPayloads_AreRejected()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        var snap = await Snapshot(admin, user.Id);

        // Validation checks
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/preview", Change("reconcile", snap.Version, reason: "abcd"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/preview", Change("lesson", snap.Version, Guid.NewGuid(), -1))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/preview", Change("lesson", snap.Version, Guid.NewGuid(), 10001))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/preview", Change("reconcile", snap.Version, Guid.NewGuid(), null))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/preview", Change("reconcile", snap.Version, key: Guid.Empty))).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Anonymized user check
        await _factory.WithDbAsync(async db =>
        {
            db.UserPrivacyCompliances.Add(new UserPrivacyCompliance { UserId = user.Id, AnonymizedAtUtc = _factory.Clock.UtcNow });
            return await db.SaveChangesAsync();
        });

        var anonPreview = await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/preview", Change("reconcile", snap.Version));
        anonPreview.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await anonPreview.Content.ReadAsStringAsync()).Should().Contain("PROGRESS_ANONYMIZED");

        var anonApply = await admin.Client.PostAsJsonAsync($"{Path(user.Id)}/apply", Change("reconcile", snap.Version));
        anonApply.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await anonApply.Content.ReadAsStringAsync()).Should().Contain("PROGRESS_ANONYMIZED");
    }
}
