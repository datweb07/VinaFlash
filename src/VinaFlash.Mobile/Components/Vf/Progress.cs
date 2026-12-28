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
        var (file, description) = State switch
        {
            ChestState.Ready => (VfIcons.Chest, AppStrings.RuongThuongDaSanSangCham),
            ChestState.Opened => (VfIcons.ChestOpened, AppStrings.RuongThuongDaMo),
            _ => (VfIcons.ChestLocked, AppStrings.RuongThuongConKhoa)
        };

        View image = Icon(file, Size);
        if (State == ChestState.Ready)
        {
            // Chỉ rương nhận được mới cử động: nắp hé, ánh sáng lọt ra
            var live = new VfLottieView("chest", "quest") { WidthRequest = Size, HeightRequest = Size };
            live.Loop("idle_ready");
            image = live;
        }

        var content = new Grid { WidthRequest = Math.Max(48, Size), HeightRequest = Math.Max(48, Size), Children = { image } };
        if (State != ChestState.Ready)
        {
            SemanticProperties.SetDescription(content, description);
        }

        if (_celebrate && !Motion.Reduced) AddConfetti(content);
        _celebrate = false;

        if (State != ChestState.Ready) return Centered(content);

        if (IsEnabled) Motion.WiggleLoop(image, 4);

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

        canvas.Loaded += (_, _) => Safely.Run(async () =>
        {
            await Motion.RunAsync(canvas, "confetti", 900, t =>
            {
                drawable.Progress = t;
                canvas.Invalidate();
            }, Easing.Linear);
            host.Remove(canvas);
        });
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
    public static readonly BindableProperty HasChestProperty = Prop<ProgressWithChest, bool>(nameof(HasChest), true);

    public bool HasChest { get => (bool)GetValue(HasChestProperty); set => SetValue(HasChestProperty, value); }
    public int Current { get => (int)GetValue(CurrentProperty); set => SetValue(CurrentProperty, value); }
    public int Target { get => (int)GetValue(TargetProperty); set => SetValue(TargetProperty, value); }
    public bool IsClaimed { get => (bool)GetValue(IsClaimedProperty); set => SetValue(IsClaimedProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    // Giữ nguyên các phần tử giữa hai lần vẽ: thanh chạy từ giá trị cũ sang mới, rương thấy được lúc "sẵn sàng" thành "đã mở"
    private readonly RewardChest _chest = new() { Size = 48 };
    private readonly VfProgressBar _bar = new() { VerticalOptions = LayoutOptions.Center };
    private readonly Label _title = Text(string.Empty, "VfHeading");
    private readonly Label _count = Text(string.Empty, "VfCaption");
    private readonly Grid _layout;

    public ProgressWithChest()
    {
        _chest.Claimed += (_, _) => Execute(Command);
        _count.HorizontalOptions = LayoutOptions.End;
        var head = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 8 };
        head.Add(_title);
        head.Add(_count, 1);

        _layout = new Grid
        {
            ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)],
            RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto)],
            ColumnSpacing = 8,
            RowSpacing = 4
        };
        _layout.Add(head);
        _layout.Add(_bar, 0, 1);
        _layout.Add(_chest, 1);
        Grid.SetRowSpan(_chest, 2);
    }

    protected override View Build()
    {
        int target = Math.Max(1, Target);
        int current = Math.Clamp(Current, 0, target);

        _title.Text = Title;
        _title.TextColor = ThemeTokenHelper.Themed("TextPrimary");
        _count.Text = $"{current}/{target}";
        _count.TextColor = ThemeTokenHelper.Themed("TextSecondary");
        _bar.Progress = (double)current / target;
        SemanticProperties.SetDescription(_bar, string.Format(AppStrings.TrenFormat, Title, current, target));
        _chest.IsVisible = HasChest;
        _chest.State = IsClaimed ? ChestState.Opened : current >= target ? ChestState.Ready : ChestState.Locked;
        return _layout;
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

    private readonly BoxView _mine = new();
    private readonly BoxView _partner = new();
    private readonly Border _track;
    private readonly Label _myLabel = Text(string.Empty, "VfCaption");
    private readonly Label _partnerLabel = Text(string.Empty, "VfCaption");
    private readonly VerticalStackLayout _layout;
    private (double Mine, double Partner)? _shown;

    public DualProgressBar()
    {
        var segments = new Grid { Children = { _partner, _mine } };
        _track = Box(segments, Colors.Transparent, Colors.Transparent, 8, 0);
        _track.HeightRequest = 16;
        // Như VfProgressBar: hai phần trượt ra ngoài mép trái không được nhận chuột
        _track.InputTransparent = true;
        _track.SizeChanged += (_, _) => { if (_shown is { } now) Show(now.Mine, now.Partner); };

        _partnerLabel.HorizontalOptions = LayoutOptions.End;
        var legend = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
        legend.Add(_myLabel);
        legend.Add(_partnerLabel, 1);
        _layout = new VerticalStackLayout { Spacing = 4, Children = { _track, legend } };
    }

    protected override View Build()
    {
        double target = Math.Max(1, Target);
        double mine = Math.Clamp(MyValue / target, 0, 1);
        double partner = Math.Clamp(PartnerValue / target, 0, 1 - mine);

        _track.BackgroundColor = ThemeTokenHelper.Themed("DisabledBg");
        _mine.Color = ThemeTokenHelper.Get("QuestProgress");
        _partner.Color = ThemeTokenHelper.Get("QuestProgressPartner");
        _myLabel.Text = string.Format(AppStrings.BanXpFormat, MyValue);
        _partnerLabel.Text = $"{PartnerName}: {PartnerValue} XP";
        _myLabel.TextColor = _partnerLabel.TextColor = ThemeTokenHelper.Themed("TextSecondary");
        SemanticProperties.SetDescription(_track, string.Format(AppStrings.BanGopXpGopXpMucFormat, MyValue, PartnerName, PartnerValue, Target));

        if (_shown is { } old && IsLoaded)
        {
            _ = Motion.Value(this, "progress", 0, 1, MotionTokens.Progress,
                t => Show(old.Mine + (mine - old.Mine) * t, old.Partner + (partner - old.Partner) * t), Easing.CubicInOut);
        }
        else
        {
            Show(mine, partner);
        }

        return _layout;
    }

    /// <summary>Hai phần rộng bằng cả thanh, trượt vào từ bên trái; phần của bạn nằm nối sau phần của tôi.</summary>
    private void Show(double mine, double partner)
    {
        _shown = (mine, partner);
        double full = _track.Width;
        if (full <= 0) return;
        _mine.TranslationX = full * mine - full;
        _partner.TranslationX = full * (mine + partner) - full;
        _mine.Opacity = mine > 0 ? 1 : 0;
        _partner.Opacity = partner > 0 ? 1 : 0;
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
    public static readonly BindableProperty IconSourceProperty = Prop<EventBadge, string>(nameof(IconSource), VfIcons.Chest);
    public static readonly BindableProperty EventNameProperty = Prop<EventBadge, string>(nameof(EventName), string.Empty);
    public static readonly BindableProperty EndsAtUtcProperty = Prop<EventBadge, DateTime?>(nameof(EndsAtUtc));
    public static readonly BindableProperty CommandProperty = Prop<EventBadge, ICommand>(nameof(Command));

    public string IconSource { get => (string)GetValue(IconSourceProperty); set => SetValue(IconSourceProperty, value); }
    public string EventName { get => (string)GetValue(EventNameProperty); set => SetValue(EventNameProperty, value); }
    public DateTime? EndsAtUtc { get => (DateTime?)GetValue(EndsAtUtcProperty); set => SetValue(EndsAtUtcProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    /// <summary>Bề ngang nút chiếm trên trang Học, kể cả đồng hồ đếm ngược.</summary>
    public const double Span = 88;

    protected override View Build()
    {
        var circle = Box(Icon(IconSource, 36), ThemeTokenHelper.Themed("SurfaceElevated"), ThemeTokenHelper.Themed("Border"), 999);
        circle.WidthRequest = 56;
        circle.HeightRequest = 56;
        circle.HorizontalOptions = LayoutOptions.Center;

        var countdown = new CountdownLabel { EndsAtUtc = EndsAtUtc, HorizontalOptions = LayoutOptions.Center };
        var stack = new VerticalStackLayout { MinimumWidthRequest = Span, Spacing = 2, Children = { circle, countdown } };

        var time = EndsAtUtc is { } end ? CountdownText.Format(end - DateTime.UtcNow) : string.Empty;
        var badge = Tappable(stack, string.Format(AppStrings.SuKienFormat, EventName, time), () => Execute(Command));
        badge.HorizontalOptions = LayoutOptions.Center;
        return badge;
    }

    protected override View BuildSkeleton() => Block(56, 56, 999);
}

public sealed record RewardTrackItem(string Label, ChestState State, string IconSource = VfIcons.ChestLocked);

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
                ChestState.Opened => (AppStrings.DaNhan, VfIcons.Done),
                ChestState.Ready => (AppStrings.ChamDeNhan, item.IconSource),
                _ => (AppStrings.ConKhoa, VfIcons.Locked)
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
