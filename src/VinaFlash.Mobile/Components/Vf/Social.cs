using VinaFlash.Mobile.Resources.Strings;
using System.Globalization;
using System.Windows.Input;
using VinaFlash.Application.Services;

namespace VinaFlash.Mobile.Components;

/// <summary>Lịch chuỗi ngày theo tháng: ngày đã học, ngày dùng khiên (có hình khiên), hôm nay (có viền).</summary>
public sealed class StreakCalendar : VfComponent
{
    private static readonly string[] WeekDays = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"];
    private static readonly IReadOnlySet<DateOnly> NoDays = new HashSet<DateOnly>();

    public static readonly BindableProperty MonthProperty = Prop<StreakCalendar, DateOnly>(nameof(Month), DateOnly.FromDateTime(DateTime.Today));
    public static readonly BindableProperty StudiedDaysProperty = Prop<StreakCalendar, IReadOnlySet<DateOnly>>(nameof(StudiedDays));
    public static readonly BindableProperty FrozenDaysProperty = Prop<StreakCalendar, IReadOnlySet<DateOnly>>(nameof(FrozenDays));
    public static readonly BindableProperty MonthChangedCommandProperty = Prop<StreakCalendar, ICommand>(nameof(MonthChangedCommand));

    public DateOnly Month { get => (DateOnly)GetValue(MonthProperty); set => SetValue(MonthProperty, value); }
    public IReadOnlySet<DateOnly>? StudiedDays { get => (IReadOnlySet<DateOnly>?)GetValue(StudiedDaysProperty); set => SetValue(StudiedDaysProperty, value); }
    public IReadOnlySet<DateOnly>? FrozenDays { get => (IReadOnlySet<DateOnly>?)GetValue(FrozenDaysProperty); set => SetValue(FrozenDaysProperty, value); }

    /// <summary>Nhận ngày đầu của tháng vừa chuyển tới để nạp dữ liệu.</summary>
    public ICommand? MonthChangedCommand { get => (ICommand?)GetValue(MonthChangedCommandProperty); set => SetValue(MonthChangedCommandProperty, value); }

    protected override View Build()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var cells = StreakCalendarGrid.Build(Month, StudiedDays ?? NoDays, FrozenDays ?? NoDays, today);

        var title = Text(string.Format(AppStrings.ThangFormat, Month.Month, Month.Year), "VfHeading");
        title.HorizontalOptions = LayoutOptions.Center;
        var header = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
        header.Add(Arrow(VfIcons.Back, AppStrings.ThangTruoc, -1));
        header.Add(title, 1);
        var next = Arrow(VfIcons.Next, AppStrings.ThangSau, 1);
        next.IsEnabled = Month.Year < today.Year || (Month.Year == today.Year && Month.Month < today.Month);
        header.Add(next, 2);

        var grid = new Grid { RowSpacing = 4 };
        for (int column = 0; column < 7; column++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int row = 0; row <= cells.Count / 7; row++) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        for (int column = 0; column < 7; column++)
        {
            var label = Text(WeekDays[column], "VfLabel");
            label.HorizontalOptions = LayoutOptions.Center;
            grid.Add(label, column, 0);
        }

        var bands = StreakBands.Of(cells);
        for (int i = 0; i < cells.Count; i++)
        {
            if (cells[i].Date is { } date) grid.Add(Day(date, cells[i], bands[i], i % 7), i % 7, i / 7 + 1);
        }

        return new VerticalStackLayout { Spacing = 8, Children = { header, grid } };
    }

    private VfIconButton Arrow(string icon, string description, int step)
    {
        var button = new VfIconButton { IconSource = icon, Description = description };
        button.Clicked += (_, _) =>
        {
            Month = new DateOnly(Month.Year, Month.Month, 1).AddMonths(step);
            Execute(MonthChangedCommand, Month);
        };
        return button;
    }

    private const double Round = 18;

    /// <summary>Những ngày giữ được chuỗi nối thành một dải; tuần học đủ bảy ngày thì cả dải ngả vàng rực; hôm nay là vòng tròn đặc.</summary>
    private static View Day(DateOnly date, CalendarCell cell, StreakBand band, int column)
    {
        bool kept = cell.Kind != CalendarDayKind.None;
        bool solidToday = cell.IsToday && cell.Kind == CalendarDayKind.Studied;
        string status = cell.Kind switch
        {
            CalendarDayKind.Studied => AppStrings.DaHoc,
            CalendarDayKind.Frozen => AppStrings.DungKhien,
            _ => cell.IsFuture ? AppStrings.ChuaToi : AppStrings.KhongHoc
        };
        var textColor = band.IsPerfectWeek || solidToday || cell.Kind == CalendarDayKind.Frozen ? ThemeTokenHelper.Get("OnGold")
            : kept ? ThemeTokenHelper.Themed("WarningText")
            : ThemeTokenHelper.Themed(cell.IsFuture ? "Disabled" : "TextPrimary");

        var holder = new Grid { HeightRequest = 40 };
        if (kept)
        {
            var strip = new Border
            {
                StrokeThickness = 0, HeightRequest = Round * 2, VerticalOptions = LayoutOptions.Center,
                // Đầu dải bo tròn, chỗ nối với ngày bên cạnh thì để thẳng cho liền mạch
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle
                {
                    CornerRadius = new CornerRadius(band.JoinsLeft ? 0 : Round, band.JoinsRight ? 0 : Round, band.JoinsLeft ? 0 : Round, band.JoinsRight ? 0 : Round)
                },
                Margin = new Thickness(band.JoinsLeft ? 0 : 3, 0, band.JoinsRight ? 0 : 3, 0)
            };
            if (band.IsPerfectWeek) strip.Background = new LinearGradientBrush([new GradientStop(Blend(column), 0), new GradientStop(Blend(column + 1), 1)], new Point(0, 0), new Point(1, 0));
            else strip.BackgroundColor = ThemeTokenHelper.Themed("WarningSoft");
            holder.Add(strip);
        }

        var number = Text(date.Day.ToString(CultureInfo.InvariantCulture), "VfCaption", textColor);
        number.HorizontalOptions = LayoutOptions.Center;
        if (kept) number.FontFamily = "NunitoExtraBold";

        var circle = Box(new Grid { Children = { number } },
            cell.Kind == CalendarDayKind.Frozen ? ThemeTokenHelper.Get("StreakFrozen") : solidToday ? ThemeTokenHelper.Get(band.IsPerfectWeek ? "GoldLight" : "WarningLight") : Colors.Transparent,
            cell.IsToday ? ThemeTokenHelper.Get(solidToday ? "OnColor" : "SecondaryLight") : Colors.Transparent, 999, 2);
        circle.WidthRequest = circle.HeightRequest = cell.Kind == CalendarDayKind.Frozen ? 32 : 36;
        circle.HorizontalOptions = circle.VerticalOptions = LayoutOptions.Center;
        holder.Add(circle);

        if (cell.Kind == CalendarDayKind.Frozen)
        {
            var shield = Icon(VfIcons.StreakFreeze, 16);
            shield.HorizontalOptions = LayoutOptions.End;
            shield.VerticalOptions = LayoutOptions.End;
            holder.Add(shield);
        }

        if (band.IsPerfectWeek) status = $"{status}, {AppStrings.TuanTronVen}";
        SemanticProperties.SetDescription(holder, string.Format(AppStrings.NgayFormat2, date.Day, status, ((cell.IsToday ? AppStrings.HomNay : string.Empty))));
        return holder;
    }

    /// <summary>Màu tại một điểm trên dải tuần trọn vẹn: vàng ở thứ Hai chuyển dần sang cam ở Chủ nhật.</summary>
    private static Color Blend(int column)
    {
        Color from = ThemeTokenHelper.Get("GoldLight"), to = ThemeTokenHelper.Get("WarningLight");
        float t = column / 7f;
        return new Color(from.Red + (to.Red - from.Red) * t, from.Green + (to.Green - from.Green) * t, from.Blue + (to.Blue - from.Blue) * t);
    }

    protected override View BuildSkeleton() => Block(-1, 296, 16);
}

/// <summary>Ảnh đại diện tròn. Không có người thì là ô "+" để mời bạn.</summary>
public sealed class AvatarBubble : VfComponent
{
    public static readonly BindableProperty DisplayNameProperty = Prop<AvatarBubble, string>(nameof(DisplayName));
    public static readonly BindableProperty SizeProperty = Prop<AvatarBubble, double>(nameof(Size), 56);
    public static readonly BindableProperty StreakProperty = Prop<AvatarBubble, int>(nameof(Streak));
    public static readonly BindableProperty CommandProperty = Prop<AvatarBubble, ICommand>(nameof(Command));
    public static readonly BindableProperty CommandParameterProperty = Prop<AvatarBubble, object>(nameof(CommandParameter));

    public static readonly BindableProperty AvatarProperty = Prop<AvatarBubble, AvatarConfigDto>(nameof(Avatar));
    public static readonly BindableProperty UserIdProperty = Prop<AvatarBubble, Guid>(nameof(UserId), Guid.Empty);

    public string? DisplayName { get => (string?)GetValue(DisplayNameProperty); set => SetValue(DisplayNameProperty, value); }

    /// <summary>Để trống khi máy chủ chưa gửi: bong bóng tự lấy gương mặt mặc định theo <see cref="UserId"/>.</summary>
    public AvatarConfigDto? Avatar { get => (AvatarConfigDto?)GetValue(AvatarProperty); set => SetValue(AvatarProperty, value); }
    public Guid UserId { get => (Guid)GetValue(UserIdProperty); set => SetValue(UserIdProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public int Streak { get => (int)GetValue(StreakProperty); set => SetValue(StreakProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }

    protected override View Build()
    {
        bool empty = string.IsNullOrWhiteSpace(DisplayName);
        View circle;
        if (empty)
        {
            var plus = Text("+", "VfTitle", ThemeTokenHelper.Themed("TextSecondary"));
            plus.HorizontalOptions = LayoutOptions.Center;
            circle = Box(plus, Colors.Transparent, ThemeTokenHelper.Themed("Border"), 999);
            circle.WidthRequest = Size;
            circle.HeightRequest = Size;
        }
        else
        {
            circle = new AvatarView(Avatar ?? (UserId == Guid.Empty ? AvatarDefaults.For(DisplayName!) : AvatarDefaults.For(UserId)), Size)
            {
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            };
        }

        var content = new Grid
        {
            WidthRequest = Math.Max(48, Size),
            HeightRequest = Math.Max(48, Size),
            Children = { circle }
        };
        if (!empty && Streak > 0)
        {
            var flame = Icon(VfIcons.Streak, 20);
            flame.HorizontalOptions = LayoutOptions.End;
            flame.VerticalOptions = LayoutOptions.End;
            content.Add(flame);
        }

        var description = empty ? AppStrings.MoiThemBan : Streak > 0 ? string.Format(AppStrings.ChuoiChungNgayFormat, DisplayName, Streak) : DisplayName!;
        // Chỉ để nhìn thì đừng làm nút: phím Tab khỏi dừng ở chỗ bấm không có gì, và chuột bấm xuyên xuống hàng bên dưới
        if (!empty && Command is null && OperatingSystem.IsWindows())
        {
            content.HorizontalOptions = LayoutOptions.Center;
            content.InputTransparent = true;
            return content;
        }

        var bubble = Tappable(content, description, () => Execute(Command, CommandParameter));
        bubble.HorizontalOptions = LayoutOptions.Center;
        return bubble;
    }

    protected override View BuildSkeleton() => Block(Size, Size, 999);
}

/// <summary>Báo đang mất mạng, không chặn việc học.</summary>
public sealed class OfflineBanner : VfComponent
{
    public static readonly BindableProperty MessageProperty = Prop<OfflineBanner, string>(
        nameof(Message), AppStrings.DangMatMangBanVanHoc);
    public static readonly BindableProperty CommandProperty = Prop<OfflineBanner, ICommand>(nameof(Command));

    public string Message { get => (string)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }

    /// <summary>Thử kết nối lại. Để trống thì banner chỉ thông báo.</summary>
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    protected override View Build()
    {
        var message = Text(Message, "VfCaption", ThemeTokenHelper.Themed("TextPrimary"));
        var grid = new Grid { ColumnSpacing = 12, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
        grid.Add(Icon(VfIcons.Offline, 32));
        grid.Add(message, 1);
        if (Command is not null)
        {
            var retry = Text(AppStrings.ThuLai, "VfCaption", ThemeTokenHelper.Themed("SecondaryText"));
            retry.FontFamily = "NunitoExtraBold";
            retry.HorizontalOptions = LayoutOptions.Center;
            var holder = new Grid { MinimumWidthRequest = 64, HeightRequest = 48, Children = { retry } };
            grid.Add(Tappable(holder, AppStrings.ThuKetNoiLai, () => Execute(Command)), 2);
        }

        var banner = Box(grid, ThemeTokenHelper.Themed("SurfaceElevated"), ThemeTokenHelper.Themed("Border"), 16);
        banner.Padding = new Thickness(12, 8);
        SemanticProperties.SetDescription(message, Message);
        return banner;
    }

    protected override View BuildSkeleton() => Block(-1, 56, 16);
}
