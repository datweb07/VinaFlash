using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Controllers.Admin;
using VinaFlash.Application.Quests;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Integration;

public sealed class AdminQuestsIntegrationTests : IClassFixture<TimedAccountLockApiFactory>
{
    private readonly TimedAccountLockApiFactory _factory;
    private const string Reason = "Adjust weekly quest catalog for learners";
    private const string BasePath = "/api/admin/quests";

    public AdminQuestsIntegrationTests(TimedAccountLockApiFactory factory)
    {
        _factory = factory;
        _factory.Clock.UtcNow = AccountLockClock.NowMicroseconds();
    }

    private static string UniqueCode(string prefix = "WEEKLY_TEST") => $"{prefix}_{Guid.NewGuid():N}"[..28].ToUpperInvariant();

    private static AdminQuestsController.CreateQuestRequest CreateReq(
        string code,
        string title = "Hoàn thành 5 bài tuần này",
        string description = "Học đều để nhận thưởng tuần",
        QuestPeriod period = QuestPeriod.Weekly,
        AchievementRuleType rule = AchievementRuleType.LessonsCompleted,
        int target = 5,
        int coins = 60,
        int gems = 2,
        bool isActive = true,
        int sortOrder = 50,
        string reason = Reason,
        Guid? key = null) =>
        new(code, title, description, (int)period, (int)rule, target, coins, gems, isActive, sortOrder, reason, key ?? Guid.NewGuid());

    [Fact]
    public async Task Endpoints_RejectAnonymousNonAdminAndMissingQuest()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var user = await _factory.CreateAccountAsync();
        foreach (var client in new[] { user.Client, _factory.CreateClient() })
        {
            var expected = client == user.Client ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
            (await client.GetAsync(BasePath)).StatusCode.Should().Be(expected);
            (await client.PostAsJsonAsync(BasePath, CreateReq(UniqueCode()))).StatusCode.Should().Be(expected);
            (await client.PutAsJsonAsync($"{BasePath}/{Guid.NewGuid()}",
                new AdminQuestsController.UpdateQuestRequest("Title", "", 1, 0, 5, 50, 0, true, 10, Reason, Guid.NewGuid(), "v1")))
                .StatusCode.Should().Be(expected);
        }

        (await admin.Client.PutAsJsonAsync($"{BasePath}/{Guid.NewGuid()}",
            new AdminQuestsController.UpdateQuestRequest("Title", "", 1, 0, 5, 50, 0, true, 10, Reason, Guid.NewGuid(), "v1")))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CreateUpdateDisableQuest_ImmediatelyAffectsLearnerQuests_WithAuditIdempotencyAndConcurrency()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);
        var learner = await _factory.CreateAccountAsync();

        var code = UniqueCode("WEEKLY_ADMIN");
        var createKey = Guid.NewGuid();
        var createReq = CreateReq(code, title: "Học 4 bài tuần này", period: QuestPeriod.Weekly,
            rule: AchievementRuleType.LessonsCompleted, target: 4, coins: 45, gems: 3, sortOrder: 15, key: createKey);

        // 1. Create + idempotent replay + key reuse + duplicate code
        var createdRes = await admin.Client.PostAsJsonAsync(BasePath, createReq);
        createdRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await createdRes.Content.ReadFromJsonAsync<AdminQuestsController.QuestRow>())!;
        created.Code.Should().Be(code);
        created.TargetValue.Should().Be(4);
        created.RewardCoins.Should().Be(45);
        created.RewardGems.Should().Be(3);

        var replayCreate = await admin.Client.PostAsJsonAsync(BasePath, createReq);
        replayCreate.StatusCode.Should().Be(HttpStatusCode.Created);
        (await replayCreate.Content.ReadFromJsonAsync<AdminQuestsController.QuestRow>())!.Id.Should().Be(created.Id);

        var reuseKey = await admin.Client.PostAsJsonAsync(BasePath, CreateReq(UniqueCode(), key: createKey));
        reuseKey.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await reuseKey.Content.ReadAsStringAsync()).Should().Contain("QUEST_KEY_REUSED");

        var dupCode = await admin.Client.PostAsJsonAsync(BasePath, CreateReq(code.ToLowerInvariant()));
        dupCode.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await dupCode.Content.ReadAsStringAsync()).Should().Contain("QUEST_CODE_EXISTS");

        // 2. Learner immediately sees new Weekly quest via existing client contract /api/quests
        var learnerQuests = (await learner.Client.GetFromJsonAsync<List<QuestProgressDto>>("/api/quests"))!;
        var visible = learnerQuests.Single(q => q.QuestId == created.Id);
        visible.Title.Should().Be("Học 4 bài tuần này");
        visible.TargetValue.Should().Be(4);
        visible.RewardCoins.Should().Be(45);
        visible.RewardGems.Should().Be(3);

        // Record a claimed progress row to verify ClaimedCount and preservation on disable
        await _factory.WithDbAsync(async db =>
        {
            db.UserQuestProgresses.Add(new UserQuestProgress
            {
                UserId = learner.Id, QuestDefinitionId = created.Id, PeriodKey = "2026-W50",
                CurrentValue = 4, IsCompleted = true, IsClaimed = true, ClaimedAtUtc = _factory.Clock.UtcNow
            });
            return await db.SaveChangesAsync();
        });

        var weeklyList = (await admin.Client.GetFromJsonAsync<List<AdminQuestsController.QuestRow>>($"{BasePath}?period=weekly&status=active"))!;
        var listed = weeklyList.Single(q => q.Id == created.Id);
        listed.ClaimedCount.Should().Be(1);

        // 3. No-op update -> 400 QUEST_UNCHANGED
        var noop = await admin.Client.PutAsJsonAsync($"{BasePath}/{created.Id}",
            new AdminQuestsController.UpdateQuestRequest(listed.Title, listed.Description, listed.Period, listed.RuleType,
                listed.TargetValue, listed.RewardCoins, listed.RewardGems, listed.IsActive, listed.SortOrder, Reason, Guid.NewGuid(), listed.Version));
        noop.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await noop.Content.ReadAsStringAsync()).Should().Contain("QUEST_UNCHANGED");

        // 4. Update target, rewards, sort order -> reflected on learner /api/quests + audit before/after
        var updateKey = Guid.NewGuid();
        var updateReq = new AdminQuestsController.UpdateQuestRequest("Học 6 bài tuần này", "Mục tiêu mới", (int)QuestPeriod.Weekly,
            (int)AchievementRuleType.LessonsCompleted, 6, 80, 5, true, 5, Reason, updateKey, listed.Version);
        (await admin.Client.PutAsJsonAsync($"{BasePath}/{created.Id}", updateReq)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await admin.Client.PutAsJsonAsync($"{BasePath}/{created.Id}", updateReq)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Stale version -> 409 QUEST_CHANGED
        var stale = await admin.Client.PutAsJsonAsync($"{BasePath}/{created.Id}",
            new AdminQuestsController.UpdateQuestRequest("Khác", "Khác", 1, 0, 7, 90, 5, true, 5, Reason, Guid.NewGuid(), listed.Version));
        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await stale.Content.ReadAsStringAsync()).Should().Contain("QUEST_CHANGED");

        var updatedLearnerQuests = (await learner.Client.GetFromJsonAsync<List<QuestProgressDto>>("/api/quests"))!;
        var updatedVisible = updatedLearnerQuests.Single(q => q.QuestId == created.Id);
        updatedVisible.Title.Should().Be("Học 6 bài tuần này");
        updatedVisible.TargetValue.Should().Be(6);
        updatedVisible.RewardCoins.Should().Be(80);
        updatedVisible.RewardGems.Should().Be(5);

        await _factory.WithDbAsync(async db =>
        {
            var audit = await db.AuditLogs.SingleAsync(a => a.Id == updateKey);
            audit.Action.Should().Be("QUEST_UPDATE");
            audit.EntityType.Should().Be("QuestDefinition");
            audit.EntityId.Should().Be(created.Id.ToString());
            using var meta = JsonDocument.Parse(audit.MetadataJson!);
            meta.RootElement.GetProperty("before").GetProperty("targetValue").GetInt32().Should().Be(4);
            meta.RootElement.GetProperty("after").GetProperty("targetValue").GetInt32().Should().Be(6);
            meta.RootElement.GetProperty("after").GetProperty("rewardCoins").GetInt32().Should().Be(80);
            return 0;
        });

        // 5. Disable quest -> hidden from learner, historical UserQuestProgress preserved
        var latest = (await admin.Client.GetFromJsonAsync<List<AdminQuestsController.QuestRow>>(BasePath))!.Single(q => q.Id == created.Id);
        (await admin.Client.PutAsJsonAsync($"{BasePath}/{created.Id}",
            new AdminQuestsController.UpdateQuestRequest(latest.Title, latest.Description, latest.Period, latest.RuleType,
                latest.TargetValue, latest.RewardCoins, latest.RewardGems, false, latest.SortOrder, Reason, Guid.NewGuid(), latest.Version)))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterDisable = (await learner.Client.GetFromJsonAsync<List<QuestProgressDto>>("/api/quests"))!;
        afterDisable.Should().NotContain(q => q.QuestId == created.Id);

        await _factory.WithDbAsync(async db =>
        {
            (await db.UserQuestProgresses.AnyAsync(p => p.UserId == learner.Id && p.QuestDefinitionId == created.Id && p.IsClaimed)).Should().BeTrue();
            return 0;
        });
    }

    [Fact]
    public async Task Validation_RejectsUnsupportedRulesZeroRewardsAndBadFilters()
    {
        var admin = await _factory.CreateAccountAsync(admin: true);

        // Unsupported rule types (StreakDays = 2, FriendsCount = 8, EventsParticipated = 9)
        (await admin.Client.PostAsJsonAsync(BasePath, CreateReq(UniqueCode(), rule: AchievementRuleType.StreakDays))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(BasePath, CreateReq(UniqueCode(), rule: AchievementRuleType.FriendsCount))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(BasePath, CreateReq(UniqueCode(), rule: AchievementRuleType.EventsParticipated))).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Zero total reward
        (await admin.Client.PostAsJsonAsync(BasePath, CreateReq(UniqueCode(), coins: 0, gems: 0))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // Invalid target, code, reason, idempotency key
        (await admin.Client.PostAsJsonAsync(BasePath, CreateReq(UniqueCode(), target: 0))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(BasePath, CreateReq("bad code!"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(BasePath, CreateReq(UniqueCode(), reason: "abc"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.PostAsJsonAsync(BasePath, CreateReq(UniqueCode(), key: Guid.Empty))).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Invalid query filters
        (await admin.Client.GetAsync($"{BasePath}?period=yearly")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.Client.GetAsync($"{BasePath}?status=deleted")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
