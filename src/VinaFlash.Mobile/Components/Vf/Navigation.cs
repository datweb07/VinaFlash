using System.Windows.Input;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components;

/// <summary>Thứ tự các tab trên thanh, từ trái sang. "Học" nằm ở nút tròn giữa.</summary>
public enum AppTab { Practice, Quests, Learn, League, Social }

/// <summary>
/// Thanh điều hướng năm tab, giữ hình dạng cũ của dự án: thanh bo tròn lõm cong ở giữa, nút "Học" nổi.
/// </summary>
public sealed class AppTabBar : VfComponent
{
    private static readonly (string Icon, Func<string> Label, string Route)[] Tabs =
    [
        (VfIcons.Practice, () => AppStrings.TabPractice, AppRoutes.Practice),
        (VfIcons.Quests, () => AppStrings.TabQuests, AppRoutes.Quests),
        (VfIcons.Learn, () => AppStrings.TabLearn, AppRoutes.Learn),
        (VfIcons.League, () => AppStrings.TabLeague, AppRoutes.League),
        (VfIcons.Friends, () => AppStrings.TabSocial, AppRoutes.Social)
    ];

    public static readonly BindableProperty ActiveTabProperty = Prop<AppTabBar, AppTab>(nameof(ActiveTab), AppTab.Learn);
    public static readonly BindableProperty BadgedTabsProperty = Prop<AppTabBar, IReadOnlyCollection<AppTab>>(nameof(BadgedTabs));

    public AppTabBar() => VerticalOptions = LayoutOptions.End;

    public AppTab ActiveTab { get => (AppTab)GetValue(ActiveTabProperty); set => SetValue(ActiveTabProperty, value); }

    /// <summary>Các tab đang có việc mới (hiện chấm đỏ).</summary>
    public IReadOnlyCollection<AppTab>? BadgedTabs { get => (IReadOnlyCollection<AppTab>?)GetValue(BadgedTabsProperty); set => SetValue(BadgedTabsProperty, value); }

    private View? _active;

    /// <summary>Biểu tượng của tab vừa mở nhún một cái.</summary>
    public void Bounce()
    {
        if (_active is not null) _ = Motion.Pulse(_active, 1.25, MotionTokens.Standard);
    }

    protected override View Build()
    {
        var root = new Grid { HeightRequest = 94, Margin = new Thickness(DesignTokens.Space8, 0, DesignTokens.Space8, DesignTokens.Space12) };
        // Dải nền kín sau nửa dưới thanh tab: nội dung cuộn qua không ló ra ở mép dưới và hai góc
        root.Add(new BoxView
        {
            Color = ThemeTokenHelper.Themed("Canvas"), InputTransparent = true, VerticalOptions = LayoutOptions.End, HeightRequest = 32 + DesignTokens.Space12,
            Margin = new Thickness(-DesignTokens.Space8, 0, -DesignTokens.Space8, -DesignTokens.Space12)
        });
        root.Add(new GraphicsView
        {
            HeightRequest = 64,
            VerticalOptions = LayoutOptions.End,
            InputTransparent = true,
            Drawable = new NotchedBarDrawable(ThemeTokenHelper.Themed("SurfaceElevated"), ThemeTokenHelper.Themed("Border"))
        });

        var row = new Grid { HeightRequest = 64, VerticalOptions = LayoutOptions.End, Padding = new Thickness(2, 0) };
        for (int i = 0; i < Tabs.Length; i++)
        {
            // Ô giữa rộng hơn để chừa đủ chỗ cho vết lõm
            row.ColumnDefinitions.Add(new ColumnDefinition(i == (int)AppTab.Learn ? new GridLength(80) : GridLength.Star));
        }

        foreach (AppTab tab in Enum.GetValues<AppTab>())
        {
            if (tab != AppTab.Learn) row.Add(SideCell(tab), (int)tab);
        }

        root.Add(row);
        root.Add(CenterButton());
        root.Add(CenterLabel());
        return root;
    }

    private View SideCell(AppTab tab)
    {
        var (icon, name, _) = Tabs[(int)tab];
        bool selected = tab == ActiveTab;

        var image = Icon(icon, 28);
        if (selected) _active = image;
        var stack = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { image, TabLabel(name(), selected) } };
        var content = new Grid { Children = { stack } };
        if (BadgedTabs?.Contains(tab) == true) content.Add(Dot(new Thickness(26, 4, 0, 0)));

        var cell = Box(content,
            selected ? ThemeTokenHelper.Themed("SecondarySoft") : Colors.Transparent,
            selected ? ThemeTokenHelper.Get("SecondaryLight") : Colors.Transparent, 12);
        cell.Margin = new Thickness(0, 6);
        return Tappable(cell, Describe(tab, name()), () => Open(tab), id: $"tab_{tab}");
    }

    private View CenterButton()
    {
        var (icon, name, _) = Tabs[(int)AppTab.Learn];
        bool selected = ActiveTab == AppTab.Learn;

        var image = Icon(icon, 32);
        if (selected) _active = image;
        var content = new Grid { Children = { image } };
        if (BadgedTabs?.Contains(AppTab.Learn) == true) content.Add(Dot(new Thickness(30, 6, 0, 0)));

        var circle = Box(content,
            ThemeTokenHelper.Themed(selected ? "SecondarySoft" : "Canvas"),
            selected ? ThemeTokenHelper.Get("SecondaryLight") : ThemeTokenHelper.Themed("Border"), 999, 3);
        var button = Tappable(circle, Describe(AppTab.Learn, name()), () => Open(AppTab.Learn), id: $"tab_{AppTab.Learn}");
        button.WidthRequest = 56;
        button.HeightRequest = 56;
        button.Margin = new Thickness(0, 4, 0, 0);
        button.HorizontalOptions = LayoutOptions.Center;
        button.VerticalOptions = LayoutOptions.Start;
        return button;
    }

    private View CenterLabel()
    {
        var label = TabLabel(Tabs[(int)AppTab.Learn].Label(), ActiveTab == AppTab.Learn);
        label.VerticalOptions = LayoutOptions.End;
        label.Margin = new Thickness(0, 0, 0, 5);
        label.InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(label, false);
        return label;
    }

    private static Label TabLabel(string name, bool selected)
    {
        var label = Text(name, "VfCaption", ThemeTokenHelper.Themed(selected ? "SecondaryText" : "TextSecondary"));
        label.FontFamily = "NunitoBold";
        label.HorizontalOptions = LayoutOptions.Center;
        label.MaxLines = 1;
        // Ô trên thanh dưới hẹp: phóng chữ hệ thống làm mất chữ, nên nhãn giữ nguyên cỡ (trình đọc màn hình vẫn đọc đủ)
        label.FontAutoScalingEnabled = false;
        return label;
    }

    private static Border Dot(Thickness margin)
    {
        var dot = Block(10, 10, 999);
        dot.BackgroundColor = ThemeTokenHelper.Get("ErrorLight");
        dot.HorizontalOptions = LayoutOptions.Center;
        dot.VerticalOptions = LayoutOptions.Start;
        dot.Margin = margin;
        return dot;
    }

    private string Describe(AppTab tab, string name) =>
        $"Tab {name}{(tab == ActiveTab ? AppStrings.DangChon : string.Empty)}{(BadgedTabs?.Contains(tab) == true ? AppStrings.CoViecMoi : string.Empty)}";

    private static AppTab? _wanted;
    private static bool _switching;

    private void Open(AppTab tab)
    {
        if (tab == ActiveTab && !_switching) return;
        _wanted = tab;
        if (!_switching) Safely.Run(SwitchAsync);
    }

    /// <summary>
    /// Đổi tab lần lượt: trang trước hiện xong mới sang trang sau, bấm dồn dập thì chỉ tới tab bấm cuối.
    /// Trên Windows, hai lần đổi chồng lên nhau làm cửa sổ trống trơn cho tới khi mở lại app.
    /// </summary>
    private static async Task SwitchAsync()
    {
        _switching = true;
        try
        {
            while (_wanted is { } tab && Shell.Current is { } shell)
            {
                _wanted = null;
                var going = shell.GoToAsync(Tabs[(int)tab].Route);
                // Lần đổi trang nào kẹt lại thì cũng không được khóa luôn thanh tab
                if (await Task.WhenAny(going, Task.Delay(2500)) == going) await going;
                for (int i = 0; i < 40 && shell.CurrentPage is { IsLoaded: false }; i++) await Task.Delay(25);
                await Task.Yield();
            }
        }
        finally
        {
            _switching = false;
        }
    }

    protected override View BuildSkeleton() => Block(-1, 64, 30);

    /// <summary>Nền thanh bo tròn với đường cong lõm (Bezier) ở giữa cho nút nổi.</summary>
    private sealed class NotchedBarDrawable(Color fill, Color stroke) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            float w = dirtyRect.Width;
            float h = dirtyRect.Height;
            if (w <= 40 || h <= 20) return;

            float r = Math.Min(30f, h / 2f);
            float cx = w / 2f;
            const float notchHalf = 60f;
            const float notchDepth = 39f;

            var path = new PathF();
            path.MoveTo(r, 1f);
            path.LineTo(cx - notchHalf, 1f);
            path.CurveTo(cx - 42f, 1f, cx - 35f, notchDepth, cx, notchDepth);
            path.CurveTo(cx + 35f, notchDepth, cx + 42f, 1f, cx + notchHalf, 1f);
            path.LineTo(w - r, 1f);
            path.CurveTo(w - 1f, 1f, w - 1f, 1f, w - 1f, r);
            path.LineTo(w - 1f, h - r);
            path.CurveTo(w - 1f, h - 1f, w - 1f, h - 1f, w - r, h - 1f);
            path.LineTo(r, h - 1f);
            path.CurveTo(1f, h - 1f, 1f, h - 1f, 1f, h - r);
            path.LineTo(1f, r);
            path.CurveTo(1f, 1f, 1f, 1f, r, 1f);
            path.Close();

            canvas.FillColor = fill;
            canvas.FillPath(path);
            canvas.StrokeColor = stroke;
            canvas.StrokeSize = 2f;
            canvas.DrawPath(path);
        }
    }
}

/// <summary>Tiêu đề tab căn trái, cùng vị trí ở mọi tab.</summary>
public sealed class TabHeader : VfComponent
{
    public static readonly BindableProperty TitleProperty = Prop<TabHeader, string>(nameof(Title), string.Empty);
    public static readonly BindableProperty TrailingProperty = Prop<TabHeader, View>(nameof(Trailing));

    public static readonly BindableProperty ShowBackProperty = Prop<TabHeader, bool>(nameof(ShowBack));
    public static readonly BindableProperty ShowProfileProperty = Prop<TabHeader, bool>(nameof(ShowProfile));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    public static readonly BindableProperty BackCommandProperty = Prop<TabHeader, ICommand>(nameof(BackCommand));

    /// <summary>Trang cần hỏi trước khi rời đi thì đặt lệnh riêng; để trống là quay lại trang trước.</summary>
    public ICommand? BackCommand { get => (ICommand?)GetValue(BackCommandProperty); set => SetValue(BackCommandProperty, value); }

    public bool ShowBack { get => (bool)GetValue(ShowBackProperty); set => SetValue(ShowBackProperty, value); }

    /// <summary>Avatar ở góc trái để mở Hồ sơ.</summary>
    public bool ShowProfile { get => (bool)GetValue(ShowProfileProperty); set => SetValue(ShowProfileProperty, value); }

    /// <summary>Nút ở góc phải (chuông, thêm bạn...).</summary>
    public View? Trailing { get => (View?)GetValue(TrailingProperty); set => SetValue(TrailingProperty, value); }

    protected override View Build()
    {
        var title = Text(Title, "VfTitle");
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level1);
        SemanticProperties.SetDescription(title, Title);

        var grid = new Grid
        {
            MinimumHeightRequest = 56,
            Padding = new Thickness(20, 4),
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)],
            ColumnSpacing = 8
        };
        if (ShowBack || ShowProfile)
        {
            View leading;
            if (ShowBack)
            {
                var back = new VfIconButton { IconSource = VfIcons.Back, Description = AppStrings.Back };
                back.Clicked += (_, _) =>
                {
                    if (BackCommand is { } command) Execute(command);
                    else _ = Shell.Current.GoToAsync("..");
                };
                leading = back;
            }
            else
            {
                leading = new ProfileButton();
            }

            grid.Padding = new Thickness(8, 4, 12, 4);
            grid.Add(leading);
        }

        grid.Add(title, 1);
        if (Trailing is { } trailing)
        {
            (trailing.Parent as Layout)?.Remove(trailing);
            grid.Add(trailing, 2);
        }

        return grid;
    }

    protected override View BuildSkeleton()
    {
        var block = Block(160, 26, 8);
        block.HorizontalOptions = LayoutOptions.Start;
        block.Margin = new Thickness(20, 15);
        return block;
    }
}

/// <summary>Nhãn mục bên trái, đếm ngược bên phải.</summary>
public sealed class SectionHeader : VfComponent
{
    public static readonly BindableProperty TitleProperty = Prop<SectionHeader, string>(nameof(Title), string.Empty);
    public static readonly BindableProperty EndsAtUtcProperty = Prop<SectionHeader, DateTime?>(nameof(EndsAtUtc));
    public static readonly BindableProperty CommandProperty = Prop<SectionHeader, ICommand>(nameof(Command));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public DateTime? EndsAtUtc { get => (DateTime?)GetValue(EndsAtUtcProperty); set => SetValue(EndsAtUtcProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    protected override View Build()
    {
        var title = Text(Title, "VfLabel");
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level2);
        SemanticProperties.SetDescription(title, Title);

        var grid = new Grid
        {
            MinimumHeightRequest = 32,
            ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)],
            ColumnSpacing = 8
        };
        grid.Add(title);
        if (EndsAtUtc is { } end) grid.Add(new CountdownLabel { EndsAtUtc = end }, 1);

        if (Command is null) return grid;
        grid.MinimumHeightRequest = 48;
        return Tappable(grid, Title, () => Execute(Command));
    }

    protected override View BuildSkeleton()
    {
        var block = Block(120, 14, 6);
        block.HorizontalOptions = LayoutOptions.Start;
        block.Margin = new Thickness(0, 9);
        return block;
    }
}

/// <summary>Dòng danh sách: biểu tượng, tên, số báo, mũi tên.</summary>
public sealed class ListRow : VfComponent, ITestName
{
    public static readonly BindableProperty IconSourceProperty = Prop<ListRow, string>(nameof(IconSource));
    public static readonly BindableProperty TitleProperty = Prop<ListRow, string>(nameof(Title), string.Empty);
    public static readonly BindableProperty BadgeCountProperty = Prop<ListRow, int>(nameof(BadgeCount));
    public static readonly BindableProperty CommandProperty = Prop<ListRow, ICommand>(nameof(Command));
    public static readonly BindableProperty CommandParameterProperty = Prop<ListRow, object>(nameof(CommandParameter));

    public string? IconSource { get => (string?)GetValue(IconSourceProperty); set => SetValue(IconSourceProperty, value); }
    string? ITestName.TestName => Title;

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public int BadgeCount { get => (int)GetValue(BadgeCountProperty); set => SetValue(BadgeCountProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }

    protected override View Build()
    {
        var grid = new Grid
        {
            MinimumHeightRequest = 56,
            Padding = new Thickness(0, 8),
            ColumnSpacing = 12,
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto)]
        };
        if (!string.IsNullOrEmpty(IconSource)) grid.Add(Icon(IconSource, 32));
        grid.Add(Text(Title, "VfHeading"), 1);
        if (BadgeCount > 0) grid.Add(Badge(BadgeCount), 2);
        grid.Add(Icon(VfIcons.Open, 16), 3);

        var description = BadgeCount > 0 ? string.Format(AppStrings.MucCanLamFormat, Title, BadgeCount) : Title;
        return Tappable(grid, description, () => Execute(Command, CommandParameter));
    }

    protected override View BuildSkeleton()
    {
        var grid = new Grid
        {
            MinimumHeightRequest = 56,
            ColumnSpacing = 12,
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)]
        };
        grid.Add(Block(32, 32, 8));
        var line = Block(180, 16, 6);
        line.HorizontalOptions = LayoutOptions.Start;
        grid.Add(line, 1);
        return grid;
    }
}

/// <summary>Nút chỉ có biểu tượng, vùng chạm 48dp. Bắt buộc có <see cref="Description"/> cho trình đọc màn hình.</summary>
public sealed class VfIconButton : VfComponent, ITestName
{
    string? ITestName.TestName => Description;

    public static readonly BindableProperty IconSourceProperty = Prop<VfIconButton, string>(nameof(IconSource), VfIcons.Settings);
    public static readonly BindableProperty DescriptionProperty = Prop<VfIconButton, string>(nameof(Description), string.Empty);
    public static readonly BindableProperty BadgeCountProperty = Prop<VfIconButton, int>(nameof(BadgeCount));
    public static readonly BindableProperty CommandProperty = Prop<VfIconButton, ICommand>(nameof(Command));

    public string IconSource { get => (string)GetValue(IconSourceProperty); set => SetValue(IconSourceProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public int BadgeCount { get => (int)GetValue(BadgeCountProperty); set => SetValue(BadgeCountProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public event EventHandler? Clicked;

    protected override View Build()
    {
        var content = new Grid { WidthRequest = 48, HeightRequest = 48, Children = { Icon(IconSource, 28) } };
        if (BadgeCount > 0)
        {
            var badge = Badge(BadgeCount);
            badge.HorizontalOptions = LayoutOptions.End;
            badge.VerticalOptions = LayoutOptions.Start;
            content.Add(badge);
        }

        var button = Tappable(content, BadgeCount > 0 ? string.Format(AppStrings.MucMoiFormat, Description, BadgeCount) : Description, () =>
        {
            Clicked?.Invoke(this, EventArgs.Empty);
            Execute(Command);
        });
        button.HorizontalOptions = LayoutOptions.Center;
        button.VerticalOptions = LayoutOptions.Center;
        return button;
    }

    protected override View BuildSkeleton() => Block(48, 48, 999);
}
