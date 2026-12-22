namespace VinaFlash.Application.Rewards;

/// <summary>
/// Triển khai thread-safe của <see cref="IRewardQueue"/> ở tầng Application (không phụ thuộc MAUI/EF Core).
/// </summary>
public sealed class RewardQueueService : IRewardQueue
{
    private readonly IRewardPersistenceStore? _store;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly List<RewardEvent> _pending = new();

    private RewardEvent? _activeReward;
    private bool _initialized;
    private bool _isPaused;

    public RewardQueueService(IRewardPersistenceStore? store = null)
    {
        _store = store;
    }

    public event EventHandler<RewardEvent>? RewardReady;

    public RewardEvent? ActiveReward => _activeReward;

    public int PendingCount
    {
        get
        {
            _lock.Wait();
            try
            {
                return _pending.Count;
            }
            finally
            {
                _lock.Release();
            }
        }
    }

    public bool IsPresenting => _activeReward is not null;

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        RewardEvent? toDispatch = null;

        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!_initialized)
            {
                _initialized = true;
                if (_store is not null)
                {
                    var saved = await _store.LoadPendingAsync(ct).ConfigureAwait(false);
                    foreach (var item in saved)
                    {
                        InsertOrMergeLocked(NormalizePriority(item), out _);
                    }
                }
            }

            toDispatch = TryDequeueNextLocked();
        }
        finally
        {
            _lock.Release();
        }

        RaiseRewardReadyIfNeeded(toDispatch);
    }

    public Task EnqueueAsync(RewardEvent rewardEvent, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rewardEvent);
        return EnqueueRangeAsync([rewardEvent], ct);
    }

    public async Task EnqueueRangeAsync(IEnumerable<RewardEvent> rewardEvents, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rewardEvents);

        RewardEvent? toDispatch = null;
        var toPersist = new List<RewardEvent>();

        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            foreach (var raw in rewardEvents)
            {
                if (raw is null) continue;

                var normalized = NormalizePriority(raw);
                if (InsertOrMergeLocked(normalized, out var persistedItem) && persistedItem is not null)
                {
                    // Tránh ghi trùng cùng 1 Id nhiều lần trong cùng batch
                    toPersist.RemoveAll(e => e.Id == persistedItem.Id);
                    toPersist.Add(persistedItem);
                }
            }

            if (_store is not null && toPersist.Count > 0)
            {
                foreach (var item in toPersist)
                {
                    await _store.UpsertAsync(item, ct).ConfigureAwait(false);
                }
            }

            toDispatch = TryDequeueNextLocked();
        }
        finally
        {
            _lock.Release();
        }

        RaiseRewardReadyIfNeeded(toDispatch);
    }

    public async Task CompleteCurrentAsync(CancellationToken ct = default)
    {
        RewardEvent? toDispatch = null;

        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_activeReward is not null)
            {
                var finishedId = _activeReward.Id;
                _activeReward = null;

                if (_store is not null)
                {
                    await _store.RemoveAsync(finishedId, ct).ConfigureAwait(false);
                }
            }

            toDispatch = TryDequeueNextLocked();
        }
        finally
        {
            _lock.Release();
        }

        RaiseRewardReadyIfNeeded(toDispatch);
    }

    public async Task PausePresentationAsync()
    {
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            _isPaused = true;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task ResumePresentationAsync(CancellationToken ct = default)
    {
        RewardEvent? toDispatch = null;

        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            _isPaused = false;
            toDispatch = TryDequeueNextLocked();
        }
        finally
        {
            _lock.Release();
        }

        RaiseRewardReadyIfNeeded(toDispatch);
    }

    public IReadOnlyList<RewardEvent> GetPendingSnapshot()
    {
        _lock.Wait();
        try
        {
            return _pending.ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    private static RewardEvent NormalizePriority(RewardEvent item)
    {
        return item.Priority > 0
            ? item
            : item with { Priority = RewardEvent.GetDefaultPriority(item.Type) };
    }

    /// <summary>
    /// Chèn sự kiện vào hàng đợi chờ theo đúng thứ tự ưu tiên, hoặc gộp với sự kiện đang chờ cùng loại + MergeKey.
    /// Không bao giờ chỉnh sửa _activeReward đang trình diễn trên màn hình.
    /// </summary>
    private bool InsertOrMergeLocked(RewardEvent incoming, out RewardEvent? persistedItem)
    {
        // Chống trùng Id (idempotent)
        if (_activeReward?.Id == incoming.Id || _pending.Any(e => e.Id == incoming.Id))
        {
            persistedItem = null;
            return false;
        }

        // Gộp sự kiện cùng loại nếu có MergeKey và cùng trạng thái IsProvisional
        if (!string.IsNullOrWhiteSpace(incoming.MergeKey))
        {
            int existingIndex = _pending.FindIndex(e =>
                e.Type == incoming.Type &&
                e.IsProvisional == incoming.IsProvisional &&
                string.Equals(e.MergeKey, incoming.MergeKey, StringComparison.Ordinal));

            if (existingIndex >= 0)
            {
                var merged = MergeEvents(_pending[existingIndex], incoming);
                _pending[existingIndex] = merged;
                SortPendingLocked();
                persistedItem = merged;
                return true;
            }
        }

        _pending.Add(incoming);
        SortPendingLocked();
        persistedItem = incoming;
        return true;
    }

    private static RewardEvent MergeEvents(RewardEvent existing, RewardEvent incoming)
    {
        int totalAmount = existing.Amount + incoming.Amount;

        string mergedTitle = existing.Type switch
        {
            RewardEventType.XpGained => $"+{totalAmount} XP",
            RewardEventType.CoinsReceived => $"+{totalAmount} Xu",
            RewardEventType.GemsReceived => $"+{totalAmount} Kim cương",
            _ => incoming.Title
        };

        string? mergedSubtitle = existing.Type switch
        {
            RewardEventType.ItemReceived => totalAmount > 1
                ? $"x{totalAmount} đã được thêm vào túi đồ"
                : existing.Subtitle,
            _ => string.IsNullOrWhiteSpace(incoming.Subtitle) ? existing.Subtitle : incoming.Subtitle
        };

        return existing with
        {
            Amount = totalAmount,
            Title = mergedTitle,
            Subtitle = mergedSubtitle,
            Priority = Math.Min(existing.Priority, incoming.Priority)
        };
    }

    private void SortPendingLocked()
    {
        _pending.Sort(static (a, b) =>
        {
            int byPriority = a.Priority.CompareTo(b.Priority);
            return byPriority != 0 ? byPriority : a.CreatedAtUtc.CompareTo(b.CreatedAtUtc);
        });
    }

    private RewardEvent? TryDequeueNextLocked()
    {
        if (_isPaused || _activeReward is not null || _pending.Count == 0)
        {
            return null;
        }

        var next = _pending[0];
        _pending.RemoveAt(0);
        _activeReward = next;
        return next;
    }

    private void RaiseRewardReadyIfNeeded(RewardEvent? reward)
    {
        if (reward is not null)
        {
            RewardReady?.Invoke(this, reward);
        }
    }
}
