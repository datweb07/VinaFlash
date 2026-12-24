namespace VinaFlash.Application.Effects;

/// <summary>Mọi tiếng động trong app. Tên file nằm trong Resources/Raw/sfx, dựng bằng tools/audio/build.py.</summary>
public enum SoundEffect
{
    TapSoft, WordSnap,
    Correct, Correct2, Correct3, Correct4, Correct5, Almost, Wrong,
    Combo5, Combo10, LessonDone, LessonPerfect, CountTick,
    StreakIgnite, StreakMilestone,
    ChestShake, ChestOpen, Coin, Gem,
    Badge, LeagueUp, EventLight
}

/// <summary>Mức ưu tiên càng cao thì càng ít bị cắt; tiếng thấp hơn tự nhỏ lại khi có tiếng quan trọng hơn.</summary>
public sealed record SoundInfo(string File, int Priority, double Milliseconds);

public static class SoundCatalog
{
    private static readonly Dictionary<SoundEffect, SoundInfo> Items = new()
    {
        [SoundEffect.TapSoft] = new("tap_soft", 0, 80),
        [SoundEffect.WordSnap] = new("word_snap", 0, 100),
        [SoundEffect.CountTick] = new("count_tick", 0, 40),
        [SoundEffect.Coin] = new("coin", 1, 200),
        [SoundEffect.Gem] = new("gem", 1, 200),
        [SoundEffect.Correct] = new("correct", 2, 450),
        [SoundEffect.Correct2] = new("correct_2", 2, 450),
        [SoundEffect.Correct3] = new("correct_3", 2, 450),
        [SoundEffect.Correct4] = new("correct_4", 2, 450),
        [SoundEffect.Correct5] = new("correct_5", 2, 450),
        [SoundEffect.Almost] = new("almost", 2, 400),
        [SoundEffect.Wrong] = new("wrong", 2, 400),
        [SoundEffect.ChestShake] = new("chest_shake", 2, 1200),
        [SoundEffect.Combo5] = new("combo_5", 3, 900),
        [SoundEffect.Combo10] = new("combo_10", 3, 900),
        [SoundEffect.ChestOpen] = new("chest_open", 4, 1200),
        [SoundEffect.StreakIgnite] = new("streak_ignite", 4, 1800),
        [SoundEffect.StreakMilestone] = new("streak_milestone", 4, 1800),
        [SoundEffect.Badge] = new("badge", 4, 1800),
        [SoundEffect.LeagueUp] = new("league_up", 4, 1800),
        [SoundEffect.EventLight] = new("event_light", 4, 1800),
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

    private readonly List<(int Id, int Priority, double EndsAt)> _voices = [];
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

        _voices.Add((++_lastId, info.Priority, nowMilliseconds + info.Milliseconds));
        int top = _voices.Max(v => v.Priority);
        return new SoundMix(_lastId, stopped, _voices.ToDictionary(v => v.Id, v => v.Priority == top ? 1.0 : DuckedVolume));
    }

    public void Clear() => _voices.Clear();
}

/// <summary>Cổng im lặng: đang đọc mẫu, đang thu âm hoặc app ở nền thì không có hiệu ứng âm thanh nào.</summary>
public sealed class SoundGate
{
    private int _holds;
    private volatile bool _background;

    public bool IsMuted => _background || Volatile.Read(ref _holds) > 0;

    /// <summary>Báo khi bắt đầu im lặng để dừng những tiếng đang kêu dở.</summary>
    public event Action? Muted;

    public void SetAppActive(bool active)
    {
        _background = !active;
        if (!active) Muted?.Invoke();
    }

    /// <summary>Giữ im lặng tới khi hủy đối tượng trả về. Gọi chồng nhau được.</summary>
    public IDisposable Hold()
    {
        Interlocked.Increment(ref _holds);
        Muted?.Invoke();
        return new Release(this);
    }

    private sealed class Release(SoundGate gate) : IDisposable
    {
        private int _done;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _done, 1) == 0) Interlocked.Decrement(ref gate._holds);
        }
    }
}
