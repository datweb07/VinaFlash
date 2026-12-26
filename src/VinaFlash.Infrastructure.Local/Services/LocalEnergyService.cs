using System.Text.Json;
using SQLite;
using VinaFlash.Application.Common;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Persistence.Models;

namespace VinaFlash.Infrastructure.Local.Services;

/// <summary>Mọi thứ cần nhớ về năng lượng trên máy, lưu thành một dòng.</summary>
public sealed record LocalEnergyState
{
    /// <summary>Chưa nghe máy chủ nói gì thì coi như không có năng lượng, để không ai bị trừ nhầm.</summary>
    public EnergyRules Rules { get; init; } = EnergyRules.Default with { Enabled = false };
    public int Balance { get; init; } = EnergyRules.Default.Max;
    public DateOnly RefilledOn { get; init; }
    public ClockMark? Mark { get; init; }

    /// <summary>Lần đầu có năng lượng trên máy này; tuần làm quen tính từ đây.</summary>
    public DateTime? FirstSeenUtc { get; init; }
    public bool WasLearning { get; init; }

    public UnlimitedReason Unlimited { get; init; }
    public DateTime? UnlimitedUntilUtc { get; init; }
    public DateTime? HeardFromServerUtc { get; init; }

    /// <summary>Bài đã trả mà chưa qua, kèm số đã trả.</summary>
    public Dictionary<Guid, int> Open { get; init; } = [];
    public List<OfflineEnergyEntry> Pending { get; init; } = [];

    public DateOnly CountedOn { get; init; }
    public int PracticeRewards { get; init; }
    public int ComboWon { get; init; }
    public int Refunds { get; init; }
    public int RefillsLeft { get; init; } = EnergyRules.Default.RefillsPerDay;
}

[Table("EnergyState")]
public sealed class EnergyStateRecord
{
    [PrimaryKey]
    public int Id { get; set; }
    public string Json { get; set; } = string.Empty;
}

public sealed class LocalEnergyService(
    LocalDbContext database,
    IApiClient api,
    ITokenStorageService tokens,
    IDateTimeProvider clock,
    IXpStreakCalculator days,
    IBootClock boot) : IEnergyClient
{
    private const int RefundsPerDay = 3;

    /// <summary>Đang có gói mà mất mạng lâu hơn mức này thì tính như thường, tới khi nối lại.</summary>
    private static readonly TimeSpan PlanOffline = TimeSpan.FromDays(3);
    private static readonly TimeSpan StartPatience = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan RefreshPatience = TimeSpan.FromSeconds(6);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _refreshing;
    private LocalEnergyState? _state;
    private string? _timeZone;
    private bool _wasLearning; // máy đã có bài học từ trước khi app có năng lượng

    public event EventHandler<EnergyDto>? Changed;

    public Task<EnergyDto> GetAsync(CancellationToken ct = default) => LockedAsync((state, _) => Task.FromResult((state, View(state))), ct);

    public async Task<EnergyDto> RefreshAsync(CancellationToken ct = default)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(ct);
        patience.CancelAfter(RefreshPatience);
        _refreshing = patience;
        try
        {
            return await LockedAsync(async (state, _) =>
            {
                state = Roll(await AskAsync(state, patience.Token).ConfigureAwait(false));
                return (state, View(state));
            }, ct).ConfigureAwait(false);
        }
        finally
        {
            if (_refreshing == patience) _refreshing = null;
        }
    }

    public Task<LessonPass> StartLessonAsync(Guid lessonId, CancellationToken ct = default)
    {
        // Người học đang chờ vào bài: việc làm mới số ở nền phải nhường
        try
        {
            _refreshing?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // vừa xong đúng lúc
        }

        return LockedAsync(async (state, signedIn) =>
        {
            if (!state.Rules.Enabled) return (state, new LessonPass(true, 0, View(state)));
            var key = Guid.NewGuid();
            if (signedIn && await CallAsync(t => api.StartEnergyLessonAsync(new StartLessonRequest(key, lessonId), t), StartPatience, ct).ConfigureAwait(false) is { } answer)
            {
                if (answer.Value is { } started)
                {
                    state = Hear(state, started.Energy);
                    if (started.Charged > 0) state.Open[lessonId] = started.Charged;
                    return (state, new LessonPass(started.Allowed, started.Charged, View(state)));
                }

                // Máy chủ bản cũ, hoặc bài chưa có trên máy chủ: không phải lỗi của người học
                if (answer.ErrorCode == "HTTP_404") return (state, new LessonPass(true, 0, View(state)));
            }

            var conn = await database.GetConnectionAsync(ct).ConfigureAwait(false);
            bool completed = await conn.Table<LessonAttemptRecord>().Where(a => a.LessonId == lessonId && a.IsPassed).CountAsync().ConfigureAwait(false) > 0;
            bool first = await conn.Table<LessonAttemptRecord>().CountAsync().ConfigureAwait(false) == 0;
            int cost = EnergyMath.CostOf(state.Rules, Unlimited(state) != UnlimitedReason.None, completed, state.Open.ContainsKey(lessonId), first);
            bool allowed = cost <= state.Balance;
            if (allowed && cost == 0) return (state, new LessonPass(true, 0, View(state)));

            // Cùng một mã với lần gọi hỏng ở trên, nên máy chủ có lỡ ghi rồi cũng không trừ hai lần
            state.Pending.Add(new OfflineEnergyEntry(key, allowed ? OfflineEnergyKind.Lesson : OfflineEnergyKind.RanOut, lessonId, Now(state)));
            if (!allowed) return (state, new LessonPass(false, 0, View(state)));
            state.Open[lessonId] = cost;
            state = state with { Balance = state.Balance - cost };
            return (state, new LessonPass(true, cost, View(state)));
        }, ct);
    }

    public Task<bool> RefundAsync(Guid lessonId, CancellationToken ct = default) => LockedAsync(async (state, signedIn) =>
    {
        if (!state.Open.TryGetValue(lessonId, out int paid) || paid <= 0) return (state, false);
        bool unsent = state.Pending.RemoveAll(p => p.Kind == OfflineEnergyKind.Lesson && p.LessonId == lessonId) > 0;
        if (signedIn && await CallAsync(t => api.RefundEnergyLessonAsync(new RefundLessonRequest(lessonId), t), StartPatience, ct).ConfigureAwait(false) is { Value: { } energy })
        {
            // Chưa từng gửi thì máy chủ không biết gì về lượt này, số nó trả về vốn đã chưa trừ
            state.Open.Remove(lessonId);
            return (Hear(state, energy), unsent || !energy.OpenLessonIds.Contains(lessonId));
        }

        // Đã báo máy chủ mà giờ mất mạng thì chưa hoàn được: bài vẫn mở, quay lại học không tốn thêm
        if ((signedIn && !unsent) || state.Refunds >= RefundsPerDay) return (state, false);
        state.Open.Remove(lessonId);
        return (state with { Balance = state.Balance + paid, Refunds = state.Refunds + 1 }, true);
    }, ct);

    public Task<Result<EnergyDto>> BuyAsync(CurrencyType currency, Guid key, CancellationToken ct = default) => LockedAsync(async (state, _) =>
    {
        var bought = await api.BuyEnergyAsync(new BuyEnergyRequest(currency, key), ct).ConfigureAwait(false);
        if (bought.Value is { } energy) state = Hear(state, energy);
        return (state, bought.Value is null ? bought : Result<EnergyDto>.Success(View(state)));
    }, ct);

    public Task<int> AddComboAsync(int won, CancellationToken ct = default) => LockedAsync((state, _) =>
    {
        int added = state.Rules.Enabled ? Math.Clamp(won, 0, Math.Max(0, state.Rules.ComboMaxPerDay - state.ComboWon)) : 0;
        return Task.FromResult((state with { Balance = state.Balance + added, ComboWon = state.ComboWon + added }, added));
    }, ct);

    public Task<int> RewardGuestPracticeAsync(CancellationToken ct = default) => LockedAsync((state, signedIn) =>
    {
        bool earns = !signedIn && state.Rules.Enabled && state.PracticeRewards < state.Rules.PracticeRewardsPerDay;
        int added = earns ? state.Rules.PracticeReward : 0;
        return Task.FromResult((earns ? state with { Balance = state.Balance + added, PracticeRewards = state.PracticeRewards + 1 } : state, added));
    }, ct);

    public Task SignOutAsync(CancellationToken ct = default) => LockedAsync((state, _) => Task.FromResult((state with
    {
        Unlimited = UnlimitedReason.None, UnlimitedUntilUtc = null, HeardFromServerUtc = null, Open = [], Pending = []
    }, true)), ct);

    // ---------------------------------------------------------------- Nghe máy chủ

    private async Task<LocalEnergyState> AskAsync(LocalEnergyState state, CancellationToken ct)
    {
        try
        {
            if (!await SignedInAsync().ConfigureAwait(false))
            {
                var features = await api.GetAuthFeaturesAsync(ct).ConfigureAwait(false);
                return features.Value is { } known ? Adopt(state, known.Energy) : state;
            }

            var sent = state.Pending.Take(SyncEnergyRequest.MaxEntries).ToList();
            var answer = sent.Count > 0
                ? await api.SyncEnergyAsync(new SyncEnergyRequest(sent), ct).ConfigureAwait(false)
                : await api.GetEnergyAsync(ct).ConfigureAwait(false);
            if (answer.Value is { } energy)
            {
                state.Pending.RemoveAll(sent.Contains);
                return Hear(state, energy);
            }

            return answer.ErrorCode == "HTTP_404" ? Adopt(state, null) : state;
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException)
        {
            return state;
        }
    }

    /// <summary>Máy chủ bản cũ không nói gì về năng lượng: coi như tắt.</summary>
    private static LocalEnergyState Adopt(LocalEnergyState state, EnergyRules? rules) =>
        state with { Rules = rules?.Safe() ?? state.Rules with { Enabled = false } };

    private LocalEnergyState Hear(LocalEnergyState state, EnergyDto energy) => state with
    {
        Rules = energy.Rules with { Enabled = energy.Enabled },
        Balance = energy.Balance,
        RefilledOn = energy.RefilledOn,
        Unlimited = energy.Unlimited,
        UnlimitedUntilUtc = energy.UnlimitedUntilUtc,
        HeardFromServerUtc = energy.ServerUtc,
        Mark = new ClockMark(energy.ServerUtc, boot.Milliseconds),
        Open = energy.OpenLessonIds.ToDictionary(id => id, id => state.Open.GetValueOrDefault(id, energy.LessonCost)),
        PracticeRewards = Math.Max(0, energy.Rules.PracticeRewardsPerDay - energy.PracticeRewardsLeft),
        RefillsLeft = energy.RefillsLeft
    };

    private static async Task<Result<T>?> CallAsync<T>(Func<CancellationToken, Task<Result<T>>> call, TimeSpan patience, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(patience);
        try
        {
            return await call(limit.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return null;
        }
    }

    // ---------------------------------------------------------------- Tính trên máy

    private DateTime Now(LocalEnergyState state) => TrustedClock.Read(state.Mark, clock.UtcNow, boot.Milliseconds);

    private DateOnly Today(LocalEnergyState state) => days.ResolveLocalDate(Now(state), _timeZone);

    private UnlimitedReason Unlimited(LocalEnergyState state)
    {
        var now = Now(state);
        if (state.HeardFromServerUtc is { } heard)
        {
            if (state.Unlimited == UnlimitedReason.None || state.UnlimitedUntilUtc <= now) return UnlimitedReason.None;
            return state.Unlimited == UnlimitedReason.Plan && now - heard > PlanOffline ? UnlimitedReason.None : state.Unlimited;
        }

        return GuestWelcomeEnds(state) > now ? state.WasLearning ? UnlimitedReason.Welcome : UnlimitedReason.Newcomer : UnlimitedReason.None;
    }

    private static DateTime? GuestWelcomeEnds(LocalEnergyState state) =>
        state.FirstSeenUtc?.AddDays(state.WasLearning ? state.Rules.VeteranDays : state.Rules.NewcomerDays);

    private EnergyDto View(LocalEnergyState state)
    {
        var rules = state.Rules;
        var unlimited = rules.Enabled ? Unlimited(state) : UnlimitedReason.None;
        var now = Now(state);
        return new EnergyDto(rules.Enabled, state.Balance, rules.Max, rules.LessonCost, unlimited,
            unlimited == UnlimitedReason.None ? null : state.HeardFromServerUtc is null ? GuestWelcomeEnds(state) : state.UnlimitedUntilUtc,
            EnergyMath.NextRefillUtc(now, _timeZone, state.RefilledOn), state.RefilledOn,
            rules.PracticeReward, Math.Max(0, rules.PracticeRewardsPerDay - state.PracticeRewards),
            rules.RefillCoins, rules.RefillGems, state.RefillsLeft, rules, [.. state.Open.Keys], now);
    }

    /// <summary>Việc của hôm nay: đầy bình, đếm lại từ đầu, và ghi mốc giờ tin được.</summary>
    private LocalEnergyState Roll(LocalEnergyState state)
    {
        var now = Now(state);
        state = state with { Mark = new ClockMark(now, boot.Milliseconds) };
        if (!state.Rules.Enabled) return state;
        if (state.FirstSeenUtc is null) state = state with { FirstSeenUtc = now, WasLearning = _wasLearning };
        var today = Today(state);
        var (balance, on, _) = EnergyMath.Refill(state.Balance, state.RefilledOn, today, state.Rules);
        state = state with { Balance = balance, RefilledOn = on };
        return today <= state.CountedOn ? state : state with
        {
            CountedOn = today, PracticeRewards = 0, ComboWon = 0, Refunds = 0, RefillsLeft = state.Rules.RefillsPerDay
        };
    }

    // ---------------------------------------------------------------- Lưu

    private async Task<bool> SignedInAsync() => !string.IsNullOrWhiteSpace(await tokens.GetAccessTokenAsync().ConfigureAwait(false));

    private async Task<T> LockedAsync<T>(Func<LocalEnergyState, bool, Task<(LocalEnergyState State, T Value)>> work, CancellationToken ct)
    {
        EnergyDto? changed = null;
        T value;
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var conn = await database.GetConnectionAsync(ct).ConfigureAwait(false);
            _state ??= Read(await conn.FindAsync<EnergyStateRecord>(1).ConfigureAwait(false));
            _timeZone = (await conn.Table<UserProfileStatsRecord>().FirstOrDefaultAsync().ConfigureAwait(false))?.TimeZoneId;
            _wasLearning = _state.FirstSeenUtc is null && await conn.Table<LessonAttemptRecord>().CountAsync().ConfigureAwait(false) > 0;
            // Bản nháp riêng: việc hỏng giữa chừng thì không để lại nửa vời
            var before = Roll(_state);
            var draft = before with { Open = new(before.Open), Pending = [.. before.Pending] };
            (var after, value) = await work(draft, await SignedInAsync().ConfigureAwait(false)).ConfigureAwait(false);
            after = Roll(after);
            var shown = View(after);
            if (!Same(View(_state), shown)) changed = shown;
            string json = JsonSerializer.Serialize(after);
            _state = after;
            await conn.InsertOrReplaceAsync(new EnergyStateRecord { Id = 1, Json = json }).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        if (changed is not null) Changed?.Invoke(this, changed);
        return value;
    }

    private static bool Same(EnergyDto a, EnergyDto b) =>
        (a.Enabled, a.Balance, a.Max, a.Unlimited, a.RefillsLeft, a.PracticeRewardsLeft, a.LessonCost) ==
        (b.Enabled, b.Balance, b.Max, b.Unlimited, b.RefillsLeft, b.PracticeRewardsLeft, b.LessonCost)
        && a.OpenLessonIds.SequenceEqual(b.OpenLessonIds);

    private static LocalEnergyState Read(EnergyStateRecord? record)
    {
        try
        {
            return record is null ? new LocalEnergyState() : JsonSerializer.Deserialize<LocalEnergyState>(record.Json) ?? new LocalEnergyState();
        }
        catch (JsonException)
        {
            return new LocalEnergyState();
        }
    }
}
