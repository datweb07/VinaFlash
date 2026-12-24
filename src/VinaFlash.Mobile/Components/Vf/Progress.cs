using VinaFlash.Mobile.Resources.Strings;
using System.Windows.Input;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Components.Rewards;

namespace VinaFlash.Mobile.Components;

public enum ChestState { Locked, Ready, Opened }

/// <summary>Rương thưởng: khóa, sẵn sàng (rung nhẹ, chạm để nhận), đã mở (pháo giấy).</summary>
public sealed class RewardChest : VfComponent
{
    public static readonly BindableProperty StateProperty = BindableProperty.Create(
        nameof(State), typeof(ChestState), typeof(RewardChest), ChestState.Locked,
        propertyChanged: (b, oldValue, newValue) =>
        {
            var chest = (RewardChest)b;
            chest._celebrate = (ChestState)oldValue == ChestState.Ready && (ChestState)newValue == ChestState.Opened;
            chest.Invalidate();
        });

    public static readonly BindableProperty SizeProperty = Prop<RewardChest, double>(nameof(Size), 56);
    public static readonly BindableProperty CommandProperty = Prop<RewardChest, ICommand>(nameof(Command));

    private bool _celebrate;

    public ChestState State { get => (ChestState)GetValue(StateProperty); set => SetValue(StateProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public event EventHandler? Claimed;

    protected override View Build()
    {
        this.AbortAnimation("shake");
        var (file, description) = State switch
        {
            ChestState.Ready => ("chest_ready.png", AppStrings.RuongThuongDaSanSangCham),
            ChestState.Opened => ("chest_open.png", AppStrings.RuongThuongDaMo),
            _ => ("chest_locked.png", AppStrings.RuongThuongConKhoa)
        };

        var image = Icon(file, Size);
        var content = new Grid { WidthRequest = Math.Max(48, Size), HeightRequest = Math.Max(48, Size), Children = { image } };
        if (State != ChestState.Ready)
        {
            SemanticProperties.SetDescription(content, description);
        }

        if (_celebrate && !ReduceMotion) AddConfetti(content);
        _celebrate = false;

        if (State != ChestState.Ready) return Centered(content);

        if (!ReduceMotion && IsEnabled)
        {
            // Lắc hai nhịp ngắn rồi nghỉ, lặp lại
            var shake = new Animation(t => image.Rotation = t < 0.3 ? 7 * Math.Sin(t / 0.3 * 4 * Math.PI) : 0);
            shake.Commit(this, "shake", length: 1600, repeat: () => true);
        }

        return Centered(Tappable(content, description, () =>
        {
            Claimed?.Invoke(this, EventArgs.Empty);
            Execute(Command);
        }));
    }

    private static View Centered(View view)
    {
        view.HorizontalOptions = LayoutOptions.Center;
        view.VerticalOptions = LayoutOptions.Center;
        return view;
    }

    private void AddConfetti(Grid host)
    {
        var drawable = new CelebrationCanvasDrawable();
        drawable.Configure(CelebrationCanvasMode.Confetti);
        var canvas = new GraphicsView { Drawable = drawable, InputTransparent = true };
        host.Add(canvas);

        var fall = new Animation(t =>
        {
            drawable.Progress = t;
            canvas.Invalidate();
        });
        fall.Commit(this, "confetti", length: 900, finished: (_, _) => host.Remove(canvas));
    }

    protected override View BuildSkeleton() => Block(Size, Size, 12);
}

/// <summary>Thanh tiến độ kết thúc bằng một rương.</summary>
public sealed class ProgressWithChest : VfComponent
{
    public static readonly BindableProperty CurrentProperty = Prop<ProgressWithChest, int>(nameof(Current));
    public static readonly BindableProperty TargetProperty = Prop<ProgressWithChest, int>(nameof(Target), 1);
    public static readonly BindableProperty IsClaimedProperty = Prop<ProgressWithChest, bool>(nameof(IsClaimed));
    public static readonly BindableProperty TitleProperty = Prop<ProgressWithChest, string>(nameof(Title), string.Empty);
    public static readonly BindableProperty CommandProperty = Prop<ProgressWithChest, ICommand>(nameof(Command));

    public int Current { get => (int)GetValue(CurrentProperty); set => SetValue(CurrentProperty, value); }
    public int Target { get => (int)GetValue(TargetProperty); set => SetValue(TargetProperty, value); }
    public bool IsClaimed { get => (bool)GetValue(IsClaimedProperty); set => SetValue(IsClaimedProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    private readonly RewardChest _chest = new() { Size = 48 };

    public ProgressWithChest()
    {
        // Giữ nguyên một rương để nó thấy được lúc chuyển từ "sẵn sàng" sang "đã mở"
        _chest.Claimed += (_, _) => Execute(Command);
    }

    protected override View Build()
    {
        int target = Math.Max(1, Target);
        int current = Math.Clamp(Current, 0, target);

        var count = Text($"{current}/{target}", "VfCaption");
        count.HorizontalOptions = LayoutOptions.End;
        var head = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 8 };
        head.Add(Text(Title, "VfHeading"));
        head.Add(count, 1);

        var bar = new VfProgressBar { Progress = (double)current / target, VerticalOptions = LayoutOptions.Center };
        SemanticProperties.SetDescription(bar, string.Format(AppStrings.TrenFormat, Title, current, target));

        (_chest.Parent as Layout)?.Remove(_chest);
        _chest.State = IsClaimed ? ChestState.Opened : current >= target ? ChestState.Ready : ChestState.Locked;

        var grid = new Grid
        {
            ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)],
            RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto)],
            ColumnSpacing = 8,
            RowSpacing = 4
        };
        grid.Add(head);
        grid.Add(bar, 0, 1);
        grid.Add(_chest, 1);
        Grid.SetRowSpan(_chest, 2);
        return grid;
    }
}

/// <summary>Một thanh, hai màu: phần của tôi và phần của bạn cùng góp vào một mục tiêu.</summary>
public sealed class DualProgressBar : VfComponent
{
    public static readonly BindableProperty MyValueProperty = Prop<DualProgressBar, int>(nameof(MyValue));
    public static readonly BindableProperty PartnerValueProperty = Prop<DualProgressBar, int>(nameof(PartnerValue));
    public static readonly BindableProperty TargetProperty = Prop<DualProgressBar, int>(nameof(Target), 1);
    public static readonly BindableProperty PartnerNameProperty = Prop<DualProgressBar, string>(nameof(PartnerName), AppStrings.BanHoc);

    public int MyValue { get => (int)GetValue(MyValueProperty); set => SetValue(MyValueProperty, value); }
    public int PartnerValue { get => (int)GetValue(PartnerValueProperty); set => SetValue(PartnerValueProperty, value); }
    public int Target { get => (int)GetValue(TargetProperty); set => SetValue(TargetProperty, value); }
    public string PartnerName { get => (string)GetValue(PartnerNameProperty); set => SetValue(PartnerNameProperty, value); }

    protected override View Build()
    {
        double target = Math.Max(1, Target);
        double mine = Math.Clamp(MyValue / target, 0, 1);
        double partner = Math.Clamp(PartnerValue / target, 0, 1 - mine);

        var segments = new Grid
        {
            ColumnSpacing = 2,
            ColumnDefinitions =
            [
                new(new GridLength(mine, GridUnitType.Star)),
                new(new GridLength(partner, GridUnitType.Star)),
                new(new GridLength(1 - mine - partner, GridUnitType.Star))
            ]
        };
        segments.Add(new BoxView { Color = ThemeTokenHelper.Get("QuestProgress") });
        segments.Add(new BoxView { Color = ThemeTokenHelper.Get("QuestProgressPartner") }, 1);

        var track = Box(segments, ThemeTokenHelper.Themed("DisabledBg"), Colors.Transparent, 8, 0);
        track.HeightRequest = 16;

        var legend = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
        legend.Add(Text(string.Format(AppStrings.BanXpFormat, MyValue), "VfCaption"));
        var other = Text($"{PartnerName}: {PartnerValue} XP", "VfCaption");
        other.HorizontalOptions = LayoutOptions.End;
        legend.Add(other, 1);

        var stack = new VerticalStackLayout { Spacing = 4, Children = { track, legend } };
        SemanticProperties.SetDescription(track, string.Format(AppStrings.BanGopXpGopXpMucFormat, MyValue, PartnerName, PartnerValue, Target));
        return stack;
    }

    protected override View BuildSkeleton() => Block(-1, 16, 8);
}

/// <summary>Đếm ngược tự cập nhật, chỉ chạy đồng hồ khi đang hiển thị.</summary>
public sealed class CountdownLabel : VfComponent
{
    public static readonly BindableProperty EndsAtUtcProperty = Prop<CountdownLabel, DateTime?>(nameof(EndsAtUtc));

    private IDispatcherTimer? _timer;
    private Label? _label;

    public CountdownLabel()
    {
        Loaded += (_, _) =>
        {
            _timer ??= CreateTimer();
            _timer.Start();
            Tick();
        };
        Unloaded += (_, _) => _timer?.Stop();
    }

    public DateTime? EndsAtUtc { get => (DateTime?)GetValue(EndsAtUtcProperty); set => SetValue(EndsAtUtcProperty, value); }

    protected override View Build()
    {
        _label = Text(string.Empty, "VfLabel", ThemeTokenHelper.Themed("WarningText"));
        Tick();
        return _label;
    }

    private IDispatcherTimer CreateTimer()
    {
        var timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(30);
        timer.Tick += (_, _) => Tick();
        return timer;
    }

    private void Tick()
    {
        if (_label is null) return;
        _label.Text = EndsAtUtc is { } end ? CountdownText.Format(end - DateTime.UtcNow) : string.Empty;
        SemanticProperties.SetDescription(_label, _label.Text);
    }

    protected override View BuildSkeleton() => Block(72, 14, 6);
}

/// <summary>Huy hiệu sự kiện tròn kèm số ngày còn lại, đặt nổi ở mép trang Học.</summary>
public sealed class EventBadge : VfComponent
{
    public static readonly BindableProperty IconSourceProperty = Prop<EventBadge, string>(nameof(IconSource), "chest_ready.png");
    public static readonly BindableProperty EventNameProperty = Prop<EventBadge, string>(nameof(EventName), string.Empty);
    public static readonly BindableProperty EndsAtUtcProperty = Prop<EventBadge, DateTime?>(nameof(EndsAtUtc));
    public static readonly BindableProperty CommandProperty = Prop<EventBadge, ICommand>(nameof(Command));

    public string IconSource { get => (string)GetValue(IconSourceProperty); set => SetValue(IconSourceProperty, value); }
    public string EventName { get => (string)GetValue(EventNameProperty); set => SetValue(EventNameProperty, value); }
    public DateTime? EndsAtUtc { get => (DateTime?)GetValue(EndsAtUtcProperty); set => SetValue(EndsAtUtcProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    protected override View Build()
    {
        var circle = Box(Icon(IconSource, 36), ThemeTokenHelper.Themed("SurfaceElevated"), ThemeTokenHelper.Themed("Border"), 999);
        circle.WidthRequest = 56;
        circle.HeightRequest = 56;
        circle.HorizontalOptions = LayoutOptions.Center;

        var countdown = new CountdownLabel { EndsAtUtc = EndsAtUtc, HorizontalOptions = LayoutOptions.Center };
        var stack = new VerticalStackLayout { MinimumWidthRequest = 112, Spacing = 2, Children = { circle, countdown } };

        var time = EndsAtUtc is { } end ? CountdownText.Format(end - DateTime.UtcNow) : string.Empty;
        var badge = Tappable(stack, string.Format(AppStrings.SuKienFormat, EventName, time), () => Execute(Command));
        badge.HorizontalOptions = LayoutOptions.Center;
        return badge;
    }

    protected override View BuildSkeleton() => Block(56, 56, 999);
}

public sealed record RewardTrackItem(string Label, ChestState State, string IconSource = "chest_locked.png");

/// <summary>Dãy mốc thưởng cuộn ngang.</summary>
public sealed class RewardTrack : VfComponent
{
    public static readonly BindableProperty ItemsProperty = Prop<RewardTrack, IReadOnlyList<RewardTrackItem>>(nameof(Items));
    public static readonly BindableProperty CommandProperty = Prop<RewardTrack, ICommand>(nameof(Command));

    public IReadOnlyList<RewardTrackItem>? Items { get => (IReadOnlyList<RewardTrackItem>?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }

    /// <summary>Nhận <see cref="RewardTrackItem"/> được chạm (chỉ mốc đã sẵn sàng).</summary>
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    protected override View Build()
    {
        var row = new HorizontalStackLayout { Spacing = 8 };
        foreach (var item in Items ?? [])
        {
            var (status, icon) = item.State switch
            {
                ChestState.Opened => (AppStrings.DaNhan, "ic_check.png"),
                ChestState.Ready => (AppStrings.ChamDeNhan, item.IconSource),
                _ => (AppStrings.ConKhoa, "ic_lock.png")
            };
            var label = Text(item.Label, "VfCaption");
            label.HorizontalOptions = LayoutOptions.Center;

            var cell = Box(
                new VerticalStackLayout { Spacing = 4, VerticalOptions = LayoutOptions.Center, Children = { Icon(icon, 36), label } },
                item.State == ChestState.Ready ? ThemeTokenHelper.Themed("WarningSoft") : ThemeTokenHelper.Themed("SurfaceElevated"),
                item.State == ChestState.Ready ? ThemeTokenHelper.Get("WarningLight") : ThemeTokenHelper.Themed("Border"), 16);
            cell.WidthRequest = 88;
            cell.HeightRequest = 88;

            row.Add(Tappable(cell, $"{item.Label}, {status}", () => Execute(Command, item), item.State == ChestState.Ready));
        }

        return new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = row };
    }

    protected override View BuildSkeleton()
    {
        var row = new HorizontalStackLayout { Spacing = 8 };
        for (int i = 0; i < 4; i++) row.Add(Block(88, 88, 16));
        return new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = row };
    }
}
