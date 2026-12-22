using FluentAssertions;
using VinaFlash.Application.Rewards;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Repositories;

namespace VinaFlash.Tests.Integration;

public sealed class SqliteRewardQueuePersistenceTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"vinaflash_rewards_{Guid.NewGuid():N}.db3");

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task SqlitePendingRewards_AppClosedMidCelebration_ShouldRestoreMergedAndOrderedQueue()
    {
        // Phiên 1: giả lập user hoàn thành bài học -> nhận nhiều phần thưởng -> app bị kill giữa chừng
        await using (var db1 = new LocalDbContext(new LocalDatabaseOptions(_dbPath)))
        {
            var store1 = new SqliteRewardPersistenceStore(db1);
            var queue1 = new RewardQueueService(store1);
            await queue1.InitializeAsync();

            await queue1.EnqueueAsync(RewardEvent.LessonCompleted("Chào hỏi", 100, 24));
            // Hai sự kiện XP nạp khi LessonCompleted đang chiếu -> phải được gộp thành +35 XP và lưu xuống SQLite
            await queue1.EnqueueAsync(RewardEvent.XpGained(20));
            await queue1.EnqueueAsync(RewardEvent.XpGained(15));
            await queue1.EnqueueAsync(RewardEvent.StreakMilestone(3));

            queue1.ActiveReward!.Type.Should().Be(RewardEventType.LessonCompleted);
            queue1.PendingCount.Should().Be(2);
            // Không gọi CompleteCurrentAsync -> giả lập app bị đóng đột ngột
        }

        // Phiên 2: mở lại SQLite database cũ -> khôi phục toàn bộ sự kiện chưa phát xong
        await using (var db2 = new LocalDbContext(new LocalDatabaseOptions(_dbPath)))
        {
            var store2 = new SqliteRewardPersistenceStore(db2);
            var queue2 = new RewardQueueService(store2);
            var played = new List<RewardEvent>();
            queue2.RewardReady += (_, e) => played.Add(e);

            await queue2.InitializeAsync();

            while (queue2.IsPresenting)
            {
                await queue2.CompleteCurrentAsync();
            }

            played.Should().HaveCount(3);
            played[0].Type.Should().Be(RewardEventType.LessonCompleted);
            played[1].Type.Should().Be(RewardEventType.XpGained);
            played[1].Amount.Should().Be(35);
            played[1].Title.Should().Be("+35 XP");
            played[2].Type.Should().Be(RewardEventType.StreakMilestone);
            played[2].Amount.Should().Be(3);

            // Sau khi phát hết, bảng PendingRewards phải trống hoàn toàn
            var remaining = await store2.LoadPendingAsync();
            remaining.Should().BeEmpty();
        }
    }
}
