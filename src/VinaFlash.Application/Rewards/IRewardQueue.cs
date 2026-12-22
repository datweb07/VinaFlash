namespace VinaFlash.Application.Rewards;

/// <summary>
/// Kho lưu trữ cục bộ các sự kiện thưởng chưa trình diễn xong,
/// đảm bảo không mất màn ăn mừng nếu ứng dụng bị đóng đột ngột giữa chừng.
/// </summary>
public interface IRewardPersistenceStore
{
    Task<IReadOnlyList<RewardEvent>> LoadPendingAsync(CancellationToken ct = default);
    Task UpsertAsync(RewardEvent rewardEvent, CancellationToken ct = default);
    Task RemoveAsync(Guid eventId, CancellationToken ct = default);
    Task ClearAsync(CancellationToken ct = default);
}

/// <summary>
/// Hàng đợi điều phối hiệu ứng thưởng dùng chung cho toàn ứng dụng.
/// Đảm bảo: có độ ưu tiên, gộp sự kiện trùng loại, phát tuần tự (không bao giờ chồng hiệu ứng),
/// và phục hồi được từ bộ nhớ cục bộ khi mở lại app.
/// </summary>
public interface IRewardQueue
{
    /// <summary>
    /// Bắn ra khi có đúng 1 sự kiện sẵn sàng để UI host trình diễn.
    /// Chỉ bắn sự kiện kế tiếp sau khi UI gọi <see cref="CompleteCurrentAsync"/>.
    /// </summary>
    event EventHandler<RewardEvent>? RewardReady;

    RewardEvent? ActiveReward { get; }
    int PendingCount { get; }
    bool IsPresenting { get; }

    /// <summary>
    /// Nạp lại các sự kiện đang chờ từ local store (gọi 1 lần khi AppShell/Host sẵn sàng).
    /// </summary>
    Task InitializeAsync(CancellationToken ct = default);

    Task EnqueueAsync(RewardEvent rewardEvent, CancellationToken ct = default);
    Task EnqueueRangeAsync(IEnumerable<RewardEvent> rewardEvents, CancellationToken ct = default);

    /// <summary>
    /// Đánh dấu hiệu ứng hiện tại đã hoàn tất (xóa khỏi pending local) và tự động phát hiệu ứng kế tiếp nếu có.
    /// </summary>
    Task CompleteCurrentAsync(CancellationToken ct = default);

    Task PausePresentationAsync();
    Task ResumePresentationAsync(CancellationToken ct = default);

    /// <summary>
    /// Ảnh chụp danh sách đang chờ (theo đúng thứ tự ưu tiên sẽ phát), dùng cho test và debug.
    /// </summary>
    IReadOnlyList<RewardEvent> GetPendingSnapshot();
}
