using FluentAssertions;
using VinaFlash.Application.Rewards;

namespace VinaFlash.Tests.Unit;

public sealed class RewardQueueServiceTests
{
    [Fact]
    public async Task EnqueueRange_ShouldDispatchInPriorityOrderWithoutOverlapping()
    {
        var sut = new RewardQueueService();
        var dispatched = new List<RewardEvent>();
        sut.RewardReady += (_, e) => dispatched.Add(e);

        var t0 = new DateTime(2026, 12, 22, 9, 0, 0, DateTimeKind.Utc);

        // Nạp ngược thứ tự ưu tiên để kiểm chứng bộ sắp xếp
        await sut.EnqueueRangeAsync([
            new RewardEvent
            {
                Type = RewardEventType.LeagueChanged,
                Title = "Lên hạng Bạc!",
                CreatedAtUtc = t0
            },
            RewardEvent.BadgeUnlocked("FIRST_LESSON", "Người mới bắt đầu", utcNow: t0.AddSeconds(1)),
            RewardEvent.StreakMilestone(7, utcNow: t0.AddSeconds(2)),
            RewardEvent.DailyGoalReached(20, utcNow: t0.AddSeconds(3)),
            RewardEvent.XpGained(24, utcNow: t0.AddSeconds(4)),
            RewardEvent.LessonCompleted("Chào hỏi cơ bản", 100, 24, utcNow: t0.AddSeconds(5))
        ]);

        // Không bao giờ chồng hiệu ứng: chỉ bắn đúng 1 sự kiện ưu tiên cao nhất
        dispatched.Should().HaveCount(1);
        dispatched[0].Type.Should().Be(RewardEventType.LessonCompleted);
        sut.IsPresenting.Should().BeTrue();
        sut.PendingCount.Should().Be(5);

        // Hoàn tất từng hiệu ứng -> phát tuần tự theo đúng độ ưu tiên
        while (sut.IsPresenting)
        {
            await sut.CompleteCurrentAsync();
        }

        dispatched.Select(e => e.Type).Should().Equal(
            RewardEventType.LessonCompleted,
            RewardEventType.XpGained,
            RewardEventType.DailyGoalReached,
            RewardEventType.StreakMilestone,
            RewardEventType.BadgeUnlocked,
            RewardEventType.LeagueChanged);
        sut.PendingCount.Should().Be(0);
    }

    [Fact]
    public async Task Enqueue_SameTypeAndMergeKeyInPending_ShouldCoalesceAmounts()
    {
        var sut = new RewardQueueService();
        var dispatched = new List<RewardEvent>();
        sut.RewardReady += (_, e) => dispatched.Add(e);

        // Giữ 1 sự kiện đang chiếu để các sự kiện XP sau nằm ở hàng đợi chờ
        await sut.EnqueueAsync(RewardEvent.LessonCompleted("Bài 1", 90, 20));

        await sut.EnqueueAsync(RewardEvent.XpGained(15, isProvisional: false));
        await sut.EnqueueAsync(RewardEvent.XpGained(10, isProvisional: false));
        await sut.EnqueueAsync(RewardEvent.XpGained(5, isProvisional: true)); // Khác IsProvisional -> KHÔNG gộp chung

        sut.PendingCount.Should().Be(2);

        await sut.CompleteCurrentAsync(); // Hết LessonCompleted -> phát XP chính thức (25 XP)
        await sut.CompleteCurrentAsync(); // Hết XP chính thức -> phát XP tạm tính offline (5 XP)
        await sut.CompleteCurrentAsync(); // Hết hàng đợi

        dispatched.Should().HaveCount(3);
        dispatched[1].Type.Should().Be(RewardEventType.XpGained);
        dispatched[1].Amount.Should().Be(25);
        dispatched[1].Title.Should().Be("+25 XP");
        dispatched[1].IsProvisional.Should().BeFalse();

        dispatched[2].Type.Should().Be(RewardEventType.XpGained);
        dispatched[2].Amount.Should().Be(5);
        dispatched[2].IsProvisional.Should().BeTrue();
    }

    [Fact]
    public async Task Enqueue_DuplicateEventId_ShouldBeIgnoredIdempotently()
    {
        var sut = new RewardQueueService();
        var dispatched = new List<RewardEvent>();
        sut.RewardReady += (_, e) => dispatched.Add(e);

        var fixedId = Guid.NewGuid();
        var reward = RewardEvent.BadgeUnlocked("STREAK_7", "Chuỗi 7 ngày") with { Id = fixedId };

        await sut.EnqueueAsync(reward);
        await sut.EnqueueAsync(reward);

        dispatched.Should().HaveCount(1);
        sut.PendingCount.Should().Be(0);

        await sut.CompleteCurrentAsync();
        dispatched.Should().HaveCount(1);
    }

    [Fact]
    public async Task PauseAndResume_ShouldHoldDispatchUntilResumed()
    {
        var sut = new RewardQueueService();
        var dispatched = new List<RewardEvent>();
        sut.RewardReady += (_, e) => dispatched.Add(e);

        await sut.PausePresentationAsync();
        await sut.EnqueueAsync(RewardEvent.XpGained(20));

        dispatched.Should().BeEmpty();
        sut.IsPresenting.Should().BeFalse();
        sut.PendingCount.Should().Be(1);

        await sut.ResumePresentationAsync();

        dispatched.Should().HaveCount(1);
        sut.IsPresenting.Should().BeTrue();
    }

    [Fact]
    public async Task PersistenceStore_AppKilledMidPresentation_ShouldRecoverActiveAndPendingEvents()
    {
        var inMemoryStore = new InMemoryRewardStore();

        // Phiên 1: nạp 2 sự kiện, sự kiện 1 đang chiếu dở thì app bị đóng (chưa gọi CompleteCurrentAsync)
        var session1 = new RewardQueueService(inMemoryStore);
        await session1.EnqueueRangeAsync([
            RewardEvent.LessonCompleted("Bài 1", 100, 24),
            RewardEvent.BadgeUnlocked("PERFECT_1", "Hoàn hảo đầu tiên")
        ]);

        session1.ActiveReward!.Type.Should().Be(RewardEventType.LessonCompleted);
        session1.PendingCount.Should().Be(1);

        // Phiên 2: app khởi động lại trên cùng store -> không mất sự kiện nào
        var session2 = new RewardQueueService(inMemoryStore);
        var recovered = new List<RewardEvent>();
        session2.RewardReady += (_, e) => recovered.Add(e);

        await session2.InitializeAsync();
        while (session2.IsPresenting)
        {
            await session2.CompleteCurrentAsync();
        }

        recovered.Select(e => e.Type).Should().Equal(
            RewardEventType.LessonCompleted,
            RewardEventType.BadgeUnlocked);
        (await inMemoryStore.LoadPendingAsync()).Should().BeEmpty();
    }

    private sealed class InMemoryRewardStore : IRewardPersistenceStore
    {
        private readonly Dictionary<Guid, RewardEvent> _items = new();

        public Task<IReadOnlyList<RewardEvent>> LoadPendingAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<RewardEvent>>(_items.Values.ToList());

        public Task UpsertAsync(RewardEvent rewardEvent, CancellationToken ct = default)
        {
            _items[rewardEvent.Id] = rewardEvent;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(Guid eventId, CancellationToken ct = default)
        {
            _items.Remove(eventId);
            return Task.CompletedTask;
        }

        public Task ClearAsync(CancellationToken ct = default)
        {
            _items.Clear();
            return Task.CompletedTask;
        }
    }
}
