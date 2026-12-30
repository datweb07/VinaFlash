namespace VinaFlash.Application.Effects;

/// <summary>Mọi tiếng động trong app. Tên file nằm trong Resources/Raw/sfx, dựng bằng tools/audio/build.py.</summary>
public enum SoundEffect
{
    TapSoft, WordSnap,
    Correct, Correct2, Correct3, Correct4, Correct5, Almost, Wrong,
    Combo5, Combo10, LessonDone, LessonPerfect, CountTick,
    StreakIgnite, StreakMilestone,
    ChestShake, ChestOpen, Coin, Gem,
    Badge, LeagueUp, EventLight,
    CardFlip, CardThrow, SheetOpen, SheetClose, Toggle, RecordStart, RecordStop,
    Purchase, DressUp, GiftSend, Message, Locked, Reaction, Good, AllDone,
    Recall1, Recall2, Recall3, Recall4, Recall5, Forget, Stat1, Stat2, Stat3,
    EnergySpend, EnergyFill, Redo
}

/// <summary>Mức ưu tiên càng cao thì càng ít bị cắt; tiếng thấp hơn tự nhỏ lại khi có tiếng quan trọng hơn.</summary>
/// <param name="File">Tên file, không có đuôi.</param>
/// <param name="Priority">Mức ưu tiên.</param>
/// <param name="Milliseconds">Độ dài tối đa.</param>
/// <param name="Variants">Số bản khác nhau của cùng một tiếng; các bản sau tên là file_b, file_c…</param>
public sealed record SoundInfo(string File, int Priority, double Milliseconds, int Variants = 1)
{
    /// <summary>File nào cũng chuẩn hóa cùng một đỉnh, nên tiếng chạm gặp hàng trăm lần phải tự nhỏ lại so với tiếng thưởng.</summary>
    public double Level { get; init; } = Priority switch { 0 => 0.45, 1 => 0.7, _ => 1 };

    public IEnumerable<string> Files => Enumerable.Range(0, Variants).Select(FileOf);

    public string FileOf(int variant) => variant == 0 ? File : $"{File}_{(char)('a' + variant)}";
}

/// <summary>Đổi bản mỗi lần phát, không bao giờ lặp lại bản vừa nghe, để tiếng hay gặp không thành máy móc.</summary>
public sealed class SoundShuffle(Random random)
{
    private readonly Dictionary<SoundEffect, int> _last = [];

    public string Next(SoundEffect effect)
    {
        var info = SoundCatalog.Get(effect);
        if (info.Variants == 1) return info.File;
        int last = _last.GetValueOrDefault(effect, -1);
        int pick = last < 0 ? random.Next(info.Variants) : (last + 1 + random.Next(info.Variants - 1)) % info.Variants;
        _last[effect] = pick;
        return info.FileOf(pick);
    }
}

public static class SoundCatalog
{
    private static readonly Dictionary<SoundEffect, SoundInfo> Items = new()
    {
        [SoundEffect.TapSoft] = new("tap_soft", 0, 80, 4),
        [SoundEffect.WordSnap] = new("word_snap", 0, 100, 4),
        [SoundEffect.CountTick] = new("count_tick", 0, 40, 3),
        [SoundEffect.Coin] = new("coin", 1, 200, 3),
        [SoundEffect.Gem] = new("gem", 1, 200),
        [SoundEffect.Correct] = new("correct", 2, 450, 3),
        [SoundEffect.Correct2] = new("correct_2", 2, 450),
        [SoundEffect.Correct3] = new("correct_3", 2, 450),
        [SoundEffect.Correct4] = new("correct_4", 2, 450),
        [SoundEffect.Correct5] = new("correct_5", 2, 450),
        [SoundEffect.Almost] = new("almost", 2, 400),
        [SoundEffect.Wrong] = new("wrong", 2, 400) { Level = 0.35 },
        [SoundEffect.ChestShake] = new("chest_shake", 2, 1200),
        [SoundEffect.Combo5] = new("combo_5", 3, 900),
        [SoundEffect.Combo10] = new("combo_10", 3, 900),
        [SoundEffect.ChestOpen] = new("chest_open", 4, 1200),
        [SoundEffect.StreakIgnite] = new("streak_ignite", 4, 1800),
        [SoundEffect.StreakMilestone] = new("streak_milestone", 4, 1800),
        [SoundEffect.Badge] = new("badge", 4, 1800),
        [SoundEffect.LeagueUp] = new("league_up", 4, 1800),
        [SoundEffect.EventLight] = new("event_light", 4, 1800),
        [SoundEffect.EnergySpend] = new("energy_spend", 1, 500),
        [SoundEffect.EnergyFill] = new("energy_fill", 3, 1000),
        [SoundEffect.Redo] = new("redo", 1, 500),
        [SoundEffect.CardFlip] = new("card_flip", 0, 180, 3),
        [SoundEffect.CardThrow] = new("card_throw", 0, 260, 2),
        [SoundEffect.SheetOpen] = new("sheet_open", 0, 240) { Level = 0.25 },
        [SoundEffect.SheetClose] = new("sheet_close", 0, 200) { Level = 0.25 },
        [SoundEffect.Toggle] = new("toggle", 0, 90),
        [SoundEffect.Locked] = new("locked", 1, 300),
        [SoundEffect.Reaction] = new("reaction", 1, 220),
        [SoundEffect.RecordStart] = new("record_start", 2, 240) { Level = 0.6 },
        [SoundEffect.RecordStop] = new("record_stop", 2, 240) { Level = 0.6 },
        [SoundEffect.Message] = new("message", 2, 450),
        [SoundEffect.Good] = new("good", 2, 700),
        [SoundEffect.Purchase] = new("purchase", 3, 700),
        [SoundEffect.DressUp] = new("dress_up", 3, 700),
        [SoundEffect.GiftSend] = new("gift_send", 3, 800),
        [SoundEffect.Recall1] = new("recall_1", 1, 420) { Level = 0.85 },
        [SoundEffect.Recall2] = new("recall_2", 1, 420) { Level = 0.85 },
        [SoundEffect.Recall3] = new("recall_3", 1, 420) { Level = 0.85 },
        [SoundEffect.Recall4] = new("recall_4", 1, 420) { Level = 0.85 },
        [SoundEffect.Recall5] = new("recall_5", 1, 420) { Level = 0.85 },
        [SoundEffect.Forget] = new("forget", 1, 360),
        [SoundEffect.Stat1] = new("stat_1", 5, 620) { Level = 0.6 },
        [SoundEffect.Stat2] = new("stat_2", 5, 620) { Level = 0.6 },
        [SoundEffect.Stat3] = new("stat_3", 5, 620) { Level = 0.6 },
        [SoundEffect.AllDone] = new("all_done", 4, 1500),
        [SoundEffect.LessonDone] = new("lesson_done", 5, 2200),
        [SoundEffect.LessonPerfect] = new("lesson_perfect", 5, 2200)
    };

    public static SoundInfo Get(SoundEffect effect) => Items[effect];
}

/// <summary>Một tiếng được phép phát, tiếng phải dừng để nhường chỗ, và âm lượng mới của mọi tiếng đang kêu.</summary>
public sealed record SoundMix(int Voice, int? StopVoice, IReadOnlyDictionary<int, double> Volumes);

/// <summary>Luật trộn tiếng: tối đa ba tiếng cùng lúc, tiếng quan trọng làm nhỏ các tiếng còn lại.</summary>
public sealed class SoundMixer(int maxVoices = 3)
{
    public const double DuckedVolume = 0.35;

    private readonly List<(int Id, int Priority, double Level, double EndsAt)> _voices = [];
    private int _lastId;

    /// <summary>Trả null nếu cả ba chỗ đang dành cho tiếng quan trọng hơn.</summary>
    public SoundMix? Admit(SoundEffect effect, double nowMilliseconds)
    {
        _voices.RemoveAll(v => v.EndsAt <= nowMilliseconds);
        var info = SoundCatalog.Get(effect);
        int? stopped = null;
        if (_voices.Count >= maxVoices)
        {
            var weakest = _voices.OrderBy(v => v.Priority).ThenBy(v => v.EndsAt).First();
            if (weakest.Priority > info.Priority) return null;
            _voices.Remove(weakest);
            stopped = weakest.Id;
        }

        _voices.Add((++_lastId, info.Priority, info.Level, nowMilliseconds + info.Milliseconds));
        int top = _voices.Max(v => v.Priority);
        return new SoundMix(_lastId, stopped, _voices.ToDictionary(v => v.Id, v => v.Priority == top ? v.Level : v.Level * DuckedVolume));
    }

    public void Clear() => _voices.Clear();
}

/// <summary>Cổng im lặng: đang đọc mẫu, đang thu âm hoặc app ở nền thì không có hiệu ứng âm thanh nào.</summary>
public sealed class SoundGate
{
    private int _holds, _listening, _asking;
    private long _soundEndsAt;
    private volatile bool _background;

    public bool IsMuted => _background || Volatile.Read(ref _holds) > 0;

    /// <summary>Báo khi bắt đầu im lặng để dừng những tiếng đang kêu dở.</summary>
    public event Action? Muted;

    /// <summary>Báo khi micro sắp mở, để cả giọng đọc và bản thu đang phát cũng dừng.</summary>
    public event Action? ListeningStarted;

    /// <summary>Báo khi app vừa bị thu nhỏ: micro phải đóng ngay.</summary>
    public event Action? WentToBackground;

    public bool IsBackground => _background;

    /// <summary>Micro đang mở: không tiếng nào được phát ra, kể cả giọng đọc.</summary>
    public bool IsListening => Volatile.Read(ref _listening) > 0;

    public void SetAppActive(bool active)
    {
        _background = !active;
        if (active) return;
        Muted?.Invoke();
        if (Volatile.Read(ref _asking) == 0) WentToBackground?.Invoke();
    }

    /// <summary>Đang hỏi quyền: hộp của hệ thống phủ lên làm app tạm dừng, nhưng người dùng chưa rời đi. Không báo thì lượt nghe đầu tiên bị hủy ngay khi vừa cho phép.</summary>
    public async Task<T> AskingAsync<T>(Func<Task<T>> ask)
    {
        Interlocked.Increment(ref _asking);
        try
        {
            return await ask();
        }
        finally
        {
            Interlocked.Decrement(ref _asking);
        }
    }

    /// <summary>Ghi lại một hiệu ứng vừa kêu, để micro biết phải đợi bao lâu.</summary>
    public void NotePlaying(double milliseconds, long now) => Volatile.Write(ref _soundEndsAt, Math.Max(Volatile.Read(ref _soundEndsAt), now + (long)milliseconds));

    /// <summary>Còn bao nhiêu mili giây nữa thì hiệu ứng đang kêu mới dứt.</summary>
    public int MillisecondsUntilQuiet(long now) => (int)Math.Clamp(Volatile.Read(ref _soundEndsAt) - now, 0, 600);

    /// <summary>Như <see cref="Hold"/>, và chặn thêm giọng đọc. Dùng trong lúc micro mở.</summary>
    public IDisposable Listen()
    {
        Interlocked.Increment(ref _listening);
        ListeningStarted?.Invoke();
        return new Release(this, Hold());
    }

    /// <summary>Giữ im lặng tới khi hủy đối tượng trả về. Gọi chồng nhau được.</summary>
    public IDisposable Hold()
    {
        Interlocked.Increment(ref _holds);
        Muted?.Invoke();
        return new Release(this);
    }

    private sealed class Release(SoundGate gate, IDisposable? hold = null) : IDisposable
    {
        private int _done;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _done, 1) != 0) return;
            if (hold is null)
            {
                Interlocked.Decrement(ref gate._holds);
                return;
            }

            Interlocked.Decrement(ref gate._listening);
            hold.Dispose();
        }
    }
}
