using System.Runtime.CompilerServices;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Nơi duy nhất được gọi API hoạt họa của MAUI. Mọi hàm: tự hủy khi view bị gỡ, kết thúc ở đúng trạng thái
/// cuối dù bị ngắt giữa chừng, và khi bật "Giảm chuyển động" thì hiện thẳng trạng thái cuối.
/// </summary>
public static class Motion
{
    /// <summary>Vượt đà nhẹ khoảng 8% rồi về đúng 1.</summary>
    public static readonly Easing Overshoot = new(t =>
    {
        const double c = MotionTokens.EmphasisOvershoot;
        double u = t - 1;
        return 1 + (c + 1) * u * u * u + c * u * u;
    });

    private sealed class Run
    {
        public required Action<double> Step { get; init; }
        public TaskCompletionSource<bool> Done { get; } = new();
        public double Rest { get; init; } = 1;
        public bool Replaced { get; set; }
        public bool IsLoop { get; init; }
    }

    private static readonly ConditionalWeakTable<VisualElement, Dictionary<string, Run>> Active = new();
    private static readonly ConditionalWeakTable<VisualElement, Dictionary<string, Action>> Loops = new();
    private static readonly HashSet<(VisualElement View, string Name)> Running = [];
    private static readonly HashSet<(VisualElement View, string Name)> Paused = [];
    private static bool _suspended;

    /// <summary>Tốc độ phát, chỉ phòng thử thay đổi (0,25 = chậm bốn lần).</summary>
    public static double Speed { get; set; } = 1;

    public static bool Reduced =>
        IPlatformApplication.Current?.Services.GetService<IReduceMotionService>()?.IsReduceMotionEnabled ?? false;

    // ---------------------------------------------------------------- Lõi

    /// <summary>
    /// Chạy <paramref name="step"/> từ 0 tới 1. Trả về true nếu chạy hết, false nếu bị ngắt.
    /// Hủy <paramref name="skip"/> thì nhảy thẳng tới khung cuối.
    /// </summary>
    public static Task<bool> RunAsync(
        VisualElement view, string name, double milliseconds, Action<double> step,
        Easing? easing = null, CancellationToken skip = default, bool evenIfReduced = false)
    {
        Stop(view, name, settle: false);
        if (milliseconds <= 0 || skip.IsCancellationRequested || !view.IsLoaded || _suspended || (Reduced && !evenIfReduced))
        {
            step(1);
            return Task.FromResult(true);
        }

        var run = new Run { Step = step };
        Track(view, name, run);
        var registration = skip.Register(() => MainThread.BeginInvokeOnMainThread(() => Stop(view, name)));
        new Animation(step).Commit(view, name, 16, Length(milliseconds), easing ?? Easing.CubicOut, (_, cancelled) =>
        {
            registration.Dispose();
            Finish(view, name, run, cancelled);
        });
        return run.Done.Task;
    }

    /// <summary>
    /// Lặp đều cho tới khi gọi <see cref="Stop"/>. View chưa hiện hoặc bị gỡ thì đứng yên ở <paramref name="rest"/>,
    /// hiện lại thì chạy tiếp; app xuống nền thì tạm dừng. Giảm chuyển động: không bao giờ lặp.
    /// </summary>
    /// <remarks>
    /// <paramref name="laps"/> lớn hơn 0 thì chạy đủ số vòng rồi nghỉ ở <paramref name="rest"/>; lần sau view hiện lại sẽ chạy tiếp.
    /// Bằng 0 là không nghỉ, chỉ dành cho thứ sẽ tự hết: đang tải, đang nói, đang chờ mở rương. Bỏ trống là hoạt họa chờ, xem <see cref="Idle"/>.
    /// </remarks>
    public static void Loop(VisualElement view, string name, double milliseconds, Action<double> step, double rest = 0, int? laps = null)
    {
        int most = laps ?? Idle(milliseconds);
        Stop(view, name, settle: false);
        if (!Loops.TryGetValue(view, out var loops))
        {
            Loops.Add(view, loops = []);
            view.Loaded += (sender, _) =>
            {
                if (Loops.TryGetValue((VisualElement)sender!, out var waiting))
                {
                    foreach (var begin in waiting.Values.ToArray()) begin();
                }
            };
        }

        loops[name] = Start;
        Start();

        void Start()
        {
            if (IsRunning(view, name)) return;
            if (Reduced || !view.IsLoaded || _suspended)
            {
                step(rest);
                if (_suspended && view.IsLoaded) Paused.Add((view, name));
                return;
            }

            var run = new Run { Step = step, Rest = rest, IsLoop = true };
            Track(view, name, run);
            int frame = 0, done = 0, hidden = 0;
            bool visible = true, rested = false;
            new Animation(t =>
            {
                // Cuộn khỏi màn hình thì thôi vẽ, cuộn lại thì chạy tiếp
                if (frame++ % 20 == 0)
                {
                    // Trang đã đóng mà nền tảng không báo Unloaded (Windows): tự dừng, nếu không vòng lặp chạy mãi và giữ cả trang lại
                    if (!view.IsLoaded) view.Dispatcher.Dispatch(() => Abort(view, name, settle: true));
                    visible = IsOnScreen(view);
                    hidden = visible ? 0 : hidden + 1;
                    // Bị trang khác che: giữ nhịp 60 lần một giây chỉ để không vẽ gì vẫn tốn pin, nên dừng hẳn và thỉnh thoảng ngó lại
                    if (hidden == 2) view.Dispatcher.Dispatch(() => { Abort(view, name, settle: true); WaitUntilSeen(); });
                }

                if (visible) step(t);
            }).Commit(view, name, 16, Length(milliseconds), Easing.Linear,
                (_, cancelled) => { if (cancelled || rested) Finish(view, name, run, true); },
                () =>
                {
                    rested = most > 0 && ++done >= most;
                    return !run.Replaced && !rested;
                });
        }

        void WaitUntilSeen() => view.Dispatcher.StartTimer(TimeSpan.FromMilliseconds(400), () =>
        {
            if (!view.IsLoaded || IsRunning(view, name) || !Loops.TryGetValue(view, out var mine) || !mine.TryGetValue(name, out var begin) || begin != Start) return false;
            if (_suspended)
            {
                Paused.Add((view, name));
                return false;
            }

            if (!IsOnScreen(view)) return true;
            Start();
            return false;
        });
    }

    /// <summary>Dừng một chuyển động. <paramref name="settle"/> = true thì đưa về trạng thái cuối.</summary>
    public static void Stop(VisualElement view, string name, bool settle = true)
    {
        if (Loops.TryGetValue(view, out var loops)) loops.Remove(name);
        Abort(view, name, settle);
    }

    private static void Abort(VisualElement view, string name, bool settle)
    {
        if (!Active.TryGetValue(view, out var runs) || !runs.TryGetValue(name, out var run)) return;
        run.Replaced = !settle;
        view.AbortAnimation(name);
        if (runs.TryGetValue(name, out var left) && left == run) Finish(view, name, run, true);
    }

    public static bool IsRunning(VisualElement view, string name) =>
        Active.TryGetValue(view, out var runs) && runs.ContainsKey(name);

    /// <summary>App xuống nền: dừng mọi vòng lặp. Quay lại: chạy tiếp.</summary>
    public static void SetAppActive(bool active)
    {
        if (_suspended == !active) return;
        _suspended = !active;
        if (_suspended)
        {
            foreach (var (view, name) in Running.ToArray())
            {
                Abort(view, name, settle: true);
                Paused.Add((view, name));
            }

            return;
        }

        foreach (var (view, name) in Paused.ToArray())
        {
            if (Loops.TryGetValue(view, out var loops) && loops.TryGetValue(name, out var begin)) begin();
        }

        Paused.Clear();
    }

    private static bool IsOnScreen(VisualElement view)
    {
        // Khung cha bị ẩn thì chính nó vẫn IsVisible, còn Android vẫn trả lời "thấy" theo chỗ nằm cũ: khung xương từng chạy mãi sau khi tải xong
        for (Element? e = view; e is not null; e = e.Parent)
        {
            if (e is VisualElement { IsVisible: false }) return false;
        }

#if ANDROID
        return view.Handler?.PlatformView is not Android.Views.View native || native.GetGlobalVisibleRect(new Android.Graphics.Rect());
#elif VF_APPLE
        return Platforms.Apple.Screen.IsVisible(view);
#else
        return true;
#endif
    }

    private static uint Length(double milliseconds) => (uint)Math.Max(1, milliseconds / Math.Max(0.05, Speed));

    private static void Track(VisualElement view, string name, Run run)
    {
        if (!Active.TryGetValue(view, out var runs))
        {
            Active.Add(view, runs = []);
            view.Unloaded += (sender, _) => StopAll((VisualElement)sender!);
        }

        runs[name] = run;
        if (run.IsLoop) Running.Add((view, name));
    }

    private static void StopAll(VisualElement view)
    {
        if (!Active.TryGetValue(view, out var runs)) return;
        foreach (var name in runs.Keys.ToArray()) Abort(view, name, settle: true);
    }

    private static void Finish(VisualElement view, string name, Run run, bool cancelled)
    {
        if (Active.TryGetValue(view, out var runs) && runs.TryGetValue(name, out var current) && current == run) runs.Remove(name);
        if (run.IsLoop) Running.Remove((view, name));
        if (!run.Replaced) run.Step(run.Rest);
        run.Done.TrySetResult(!cancelled);
    }

    private static double Lerp(double from, double to, double t) => from + (to - from) * t;

    /// <summary>Chờ view thật sự lên màn hình rồi mới diễn; máy chậm dựng trang lâu thì không bị mất cảnh. Tối đa một giây.</summary>
    public static async Task ShownAsync(VisualElement view)
    {
        for (int i = 0; i < 100 && !view.IsLoaded; i++) await Task.Delay(10);
    }

    // ---------------------------------------------------------------- Nút và thẻ

    /// <summary>Lún xuống tức thì: không có độ trễ nào giữa ngón tay và màn hình.</summary>
    public static void PressIn(VisualElement view, double depth = DesignTokens.SizePressDepth)
    {
        Stop(view, "press", settle: false);
        view.TranslationY = depth;
    }

    public static Task PressOut(VisualElement view)
    {
        double from = view.TranslationY;
        return RunAsync(view, "press", MotionTokens.Quick, t => view.TranslationY = Lerp(from, 0, t));
    }

    /// <summary>Nhún một lần: 1 → <paramref name="peak"/> → 1.</summary>
    public static Task Pulse(VisualElement view, double peak = 1.06, double milliseconds = MotionTokens.Standard) =>
        RunAsync(view, "pulse", milliseconds, t => view.Scale = t >= 1 ? 1 : 1 + (peak - 1) * Math.Sin(t * Math.PI), Easing.Linear);

    /// <summary>Vòng sáng thở quanh chỗ cần chú ý: to nhỏ và mờ tỏ cùng nhịp.</summary>
    public static void Breathe(VisualElement view, double from, double to, double fade, double milliseconds) =>
        Loop(view, "breathe", milliseconds, t =>
        {
            double k = (1 - Math.Cos(t * 2 * Math.PI)) / 2;
            view.Scale = Lerp(from, to, k);
            view.Opacity = Lerp(1, fade, k);
        }, laps: Laps(milliseconds));

    /// <summary>Số vòng để hoạt họa chờ nghỉ sau <see cref="MotionTokens.IdleRest"/>.</summary>
    public static int Laps(double milliseconds) => Math.Max(1, (int)Math.Ceiling(MotionTokens.IdleRest / Math.Max(1, milliseconds)));

    /// <summary>
    /// Hoạt họa chờ trên Windows phải nghỉ: một vòng lặp duy nhất cũng bắt cả cửa sổ vẽ lại 60 lần mỗi giây,
    /// máy để yên mà quạt vẫn quay. Nền tảng khác giữ cách chạy cũ.
    /// </summary>
    private static int Idle(double milliseconds) =>
#if WINDOWS
        Laps(milliseconds);
#else
        0;
#endif

    /// <summary>Rương sẵn sàng: lắc hai nhịp ngắn rồi nghỉ, lặp lại.</summary>
    public static void WiggleLoop(VisualElement view, double degrees = 7, double milliseconds = 1600) =>
        Loop(view, "wiggle", milliseconds, t => view.Rotation = t < 0.3 ? degrees * Math.Sin(t / 0.3 * 4 * Math.PI) : 0);

    /// <summary>Thở đều để mời gọi chú ý.</summary>
    public static void PulseLoop(VisualElement view, double peak, double milliseconds) =>
        Loop(view, "pulse", milliseconds, t => view.Scale = 1 + (peak - 1) * (1 - Math.Cos(t * 2 * Math.PI)) / 2);

    /// <summary>Lắc ngang tắt dần, mặc định 3 nhịp biên độ 6dp trong 280ms.</summary>
    public static Task Shake(VisualElement view, double amplitude = 6, int beats = 3, double milliseconds = MotionTokens.Shake) =>
        RunAsync(view, "shake", milliseconds,
            t => view.TranslationX = t >= 1 ? 0 : amplitude * (1 - t) * Math.Sin(t * beats * 2 * Math.PI), Easing.Linear);

    /// <summary>
    /// Mừng trả lời đúng: nhún xuống, bật lên, đứng lại một nhịp rồi rơi về chỗ. <paramref name="began"/> gọi đúng một lần lúc bắt đầu bật,
    /// kể cả khi giảm chuyển động, để đổi màu; <paramref name="moved"/> nhận độ lệch cho những lớp đi cùng.
    /// </summary>
    public static Task Hop(VisualElement view, double height, double delay = 0, Action? began = null, Action<double>? moved = null)
    {
        double total = delay + HopWave.Hop;
        bool started = false;
        return RunAsync(view, "hop", total, t =>
        {
            double u = (t * total - delay) / HopWave.Hop;
            if (!started && (u > 0.12 || t >= 1))
            {
                started = true;
                began?.Invoke();
            }

            double y = t >= 1 || u <= 0 ? 0 : Keys(u, (0, 0), (0.16, 3), (0.42, -height), (0.62, -height), (0.86, 1.5), (1, 0));
            view.TranslationY = y;
            moved?.Invoke(y);
        }, Easing.Linear);
    }

    // ---------------------------------------------------------------- Xuất hiện, biến mất, đổi giá trị

    public static Task Fade(VisualElement view, double to, double milliseconds = MotionTokens.Quick)
    {
        double from = view.Opacity;
        // Mờ dần vẫn được phép khi giảm chuyển động, nhưng ngắn hơn
        return RunAsync(view, "fade", Reduced ? Math.Min(milliseconds, MotionTokens.ReducedFade) : milliseconds,
            t => view.Opacity = Lerp(from, to, t), evenIfReduced: true);
    }

    /// <summary>Bật ra với vượt đà nhẹ.</summary>
    public static Task PopIn(VisualElement view, double from = 0.6, CancellationToken skip = default, double milliseconds = MotionTokens.Emphasis)
    {
        if (Reduced)
        {
            view.Scale = 1;
            view.Opacity = 0;
            return Fade(view, 1);
        }

        return RunAsync(view, "pop", milliseconds, t =>
        {
            view.Scale = Lerp(from, 1, Overshoot.Ease(t));
            view.Opacity = Math.Min(1, t * 3);
        }, Easing.Linear, skip);
    }

    /// <summary>Trượt vào từ một khoảng lệch (dương: từ dưới lên, âm: từ trên xuống).</summary>
    public static Task SlideUp(VisualElement view, double distance, double milliseconds = MotionTokens.Standard) =>
        SlideTo(view, distance, 0, milliseconds, Easing.CubicOut);

    public static Task SlideTo(VisualElement view, double from, double to, double milliseconds, Easing? easing = null) =>
        RunAsync(view, "slide", milliseconds, t => view.TranslationY = Lerp(from, to, t), easing);

    /// <summary>Rơi từ ngoài mép trên xuống đúng chỗ, càng gần đất càng nhanh. Phần nảy do hoạt họa của vật thể lo.</summary>
    public static Task DropIn(VisualElement view, double distance, double milliseconds, CancellationToken skip = default) =>
        RunAsync(view, "drop", milliseconds, t => view.TranslationY = -distance * (1 - t), Easing.CubicIn, skip);

    /// <summary>Đi ngang từ một độ lệch tới độ lệch khác, nhún nhẹ như đang bước.</summary>
    public static Task SlideXAsync(VisualElement view, double from, double to, double milliseconds) =>
        RunAsync(view, "walk", milliseconds, t =>
        {
            view.TranslationX = Lerp(from, to, Easing.CubicOut.Ease(t));
            view.TranslationY = -8 * Math.Abs(Math.Sin(t * Math.PI * 4)) * (1 - t);
        }, Easing.Linear);

    /// <summary>Lần lượt từng phần tử, cách nhau <see cref="MotionTokens.Stagger"/>.</summary>
    public static async Task StaggerIn(IEnumerable<VisualElement> views, double rise = 12, CancellationToken skip = default)
    {
        var list = views.ToList();
        foreach (var view in list) view.Opacity = 0;
        var running = new List<Task>();
        foreach (var view in list)
        {
            running.Add(RunAsync(view, "pop", MotionTokens.Standard, t =>
            {
                view.Opacity = t;
                view.TranslationY = Lerp(rise, 0, t);
            }, skip: skip));
            await Delay(MotionTokens.Stagger, skip);
        }

        await Task.WhenAll(running);
    }

    /// <summary>Mờ đi, đổi nội dung, hiện lại.</summary>
    public static async Task FadeSwap(VisualElement view, Action swap)
    {
        await Fade(view, 0, MotionTokens.ReducedFade);
        swap();
        await Fade(view, 1);
    }

    /// <summary>Đổi một giá trị từ cũ sang mới (thanh tiến độ, độ cao, màu…).</summary>
    public static Task Value(VisualElement view, string name, double from, double to, double milliseconds, Action<double> apply, Easing? easing = null) =>
        RunAsync(view, name, milliseconds, t => apply(Lerp(from, to, t)), easing);

    /// <summary>Chuyển màu từ cũ sang mới.</summary>
    public static Task Tint(VisualElement view, string name, Color from, Color to, Action<Color> apply, double milliseconds = MotionTokens.Quick) =>
        RunAsync(view, name, milliseconds, t => apply(t >= 1 ? to : new Color(
            (float)Lerp(from.Red, to.Red, t), (float)Lerp(from.Green, to.Green, t),
            (float)Lerp(from.Blue, to.Blue, t), (float)Lerp(from.Alpha, to.Alpha, t))));

    /// <summary>Lật thẻ quanh trục dọc; <paramref name="swap"/> đổi mặt đúng lúc thẻ đứng nghiêng.</summary>
    public static async Task Flip(VisualElement view, Action swap)
    {
        await RunAsync(view, "flip", MotionTokens.Quick, t => view.RotationY = 90 * t, Easing.CubicIn);
        swap();
        await RunAsync(view, "flip", MotionTokens.Quick, t => view.RotationY = -90 * (1 - t), Easing.CubicOut);
    }

    /// <summary>Thẻ mới trượt vào từ bên phải.</summary>
    public static Task SlideIn(VisualElement view, double distance = 40, double milliseconds = MotionTokens.Standard) =>
        RunAsync(view, "slide-in", milliseconds, t =>
        {
            view.TranslationX = distance * (1 - t);
            view.Opacity = t;
        });

    /// <summary>Thẻ cũ lùi sang trái và mờ đi. Cùng tên với <see cref="SlideIn"/> nên thẻ mới luôn thắng.</summary>
    public static Task SlideOut(VisualElement view, double distance = 40, double milliseconds = MotionTokens.QuestionOut) =>
        RunAsync(view, "slide-in", milliseconds, t =>
        {
            view.TranslationX = -distance * t;
            view.Opacity = 1 - t;
        }, Easing.CubicIn);

    /// <summary>Giá trị theo các mốc (thời điểm 0..1, giá trị), êm ở giữa hai mốc. Dùng cho kịch bản nhiều nhịp.</summary>
    public static double Keys(double t, params ReadOnlySpan<(double At, double Value)> keys) => Keyframes.At(t, keys);

    /// <summary>Số đếm lên. <paramref name="tick"/> gọi mỗi khi con số trên màn hình thật sự đổi.</summary>
    public static Task CountUp(Label label, int from, int to, Func<int, string>? format = null, double milliseconds = MotionTokens.Progress,
        Action? tick = null, CancellationToken skip = default)
    {
        int shown = int.MinValue;
        return RunAsync(label, "count", milliseconds, t =>
        {
            int value = (int)Math.Round(Lerp(from, to, t));
            if (value == shown) return;
            bool first = shown == int.MinValue;
            shown = value;
            label.Text = format?.Invoke(value) ?? value.ToString();
            if (!first && t < 1) tick?.Invoke();
        }, skip: skip);
    }

    /// <summary>
    /// Bay theo đường cong tới độ lệch (<paramref name="dx"/>, <paramref name="dy"/>) so với chỗ đứng, thu nhỏ dần.
    /// Đường cong phồng sang một bên <paramref name="bend"/> dp.
    /// </summary>
    public static Task FlyTo(VisualElement view, double dx, double dy, double bend = 60, double endScale = 0.5,
        double milliseconds = MotionTokens.Emphasis, CancellationToken skip = default)
    {
        double x0 = view.TranslationX, y0 = view.TranslationY, s0 = view.Scale;
        double length = Math.Max(1, Math.Sqrt((dx - x0) * (dx - x0) + (dy - y0) * (dy - y0)));
        double cx = (x0 + dx) / 2 + (dy - y0) / length * bend, cy = (y0 + dy) / 2 - (dx - x0) / length * bend;
        return RunAsync(view, "fly", milliseconds, t =>
        {
            double u = 1 - t;
            view.TranslationX = u * u * x0 + 2 * u * t * cx + t * t * dx;
            view.TranslationY = u * u * y0 + 2 * u * t * cy + t * t * dy;
            view.Scale = Lerp(s0, endScale, t);
        }, Easing.CubicIn, skip);
    }

    /// <summary>Chờ theo tốc độ phòng thử; bị bỏ qua hoặc đang giảm chuyển động thì không chờ.</summary>
    public static async Task Delay(double milliseconds, CancellationToken skip = default)
    {
        if (Reduced || skip.IsCancellationRequested) return;
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(milliseconds / Math.Max(0.05, Speed)), skip);
        }
        catch (TaskCanceledException)
        {
            // Người dùng chạm để bỏ qua
        }
    }
}
