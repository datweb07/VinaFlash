using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>Thanh năm tab phẳng, sát đáy (mục 4.1).</summary>
public sealed class AppTabBar : VfComponent
{
    private static readonly (string Icon, string Label)[] Tabs =
    [
        ("tab_learn.png", "Học"),
        ("tab_practice.png", "Luyện tập"),
        ("tab_quests.png", "Nhiệm vụ"),
        ("tab_league.png", "Giải đấu"),
        ("tab_social.png", "Bạn bè")
    ];

    public static readonly BindableProperty SelectedIndexProperty = Prop<AppTabBar, int>(nameof(SelectedIndex));
    public static readonly BindableProperty BadgedTabsProperty = Prop<AppTabBar, IReadOnlyCollection<int>>(nameof(BadgedTabs));
    public static readonly BindableProperty CommandProperty = Prop<AppTabBar, ICommand>(nameof(Command));

    public int SelectedIndex { get => (int)GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }

    /// <summary>Chỉ số các tab đang có việc mới (hiện chấm đỏ).</summary>
    public IReadOnlyCollection<int>? BadgedTabs { get => (IReadOnlyCollection<int>?)GetValue(BadgedTabsProperty); set => SetValue(BadgedTabsProperty, value); }

    /// <summary>Nhận chỉ số tab được chọn.</summary>
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public event EventHandler<int>? TabSelected;

    protected override View Build()
    {
        var row = new Grid { HeightRequest = 64, Padding = new Thickness(4, 4), ColumnSpacing = 4 };

        for (int i = 0; i < Tabs.Length; i++)
        {
            int index = i;
            var (icon, name) = Tabs[i];
            bool selected = i == SelectedIndex;
            bool badged = BadgedTabs?.Contains(i) == true;

            var label = Text(name, "VfCaption", ThemeTokenHelper.Themed(selected ? "SecondaryText" : "TextSecondary"));
            label.FontSize = 11;
            label.FontFamily = "NunitoExtraBold";
            label.HorizontalOptions = LayoutOptions.Center;
            label.MaxLines = 1;

            var stack = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { Icon(icon, 28), label } };
            var content = new Grid { Children = { stack } };
            if (badged)
            {
                var dot = Block(10, 10, 999);
                dot.BackgroundColor = ThemeTokenHelper.Get("ErrorLight");
                dot.HorizontalOptions = LayoutOptions.Center;
                dot.VerticalOptions = LayoutOptions.Start;
                dot.Margin = new Thickness(28, 4, 0, 0);
                content.Add(dot);
            }

            var cell = Box(content,
                selected ? ThemeTokenHelper.Themed("SecondarySoft") : Colors.Transparent,
                selected ? ThemeTokenHelper.Get("SecondaryLight") : Colors.Transparent, 12);

            var description = $"Tab {name}{(selected ? ", đang chọn" : string.Empty)}{(badged ? ", có việc mới" : string.Empty)}";
            row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            row.Add(Tappable(cell, description, () =>
            {
                SelectedIndex = index;
                TabSelected?.Invoke(this, index);
                Execute(Command, index);
            }), i);
        }

        var border = new BoxView { HeightRequest = 2, Color = ThemeTokenHelper.Themed("Border") };
        return new VerticalStackLayout
        {
            BackgroundColor = ThemeTokenHelper.Themed("Canvas"),
            Children = { border, row }
        };
    }

    protected override View BuildSkeleton() => Block(-1, 66, 0);
}

/// <summary>Tiêu đề tab căn trái, cùng vị trí ở mọi tab.</summary>
public sealed class TabHeader : VfComponent
{
    public static readonly BindableProperty TitleProperty = Prop<TabHeader, string>(nameof(Title), string.Empty);
    public static readonly BindableProperty TrailingProperty = Prop<TabHeader, View>(nameof(Trailing));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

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
            ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)],
            ColumnSpacing = 8
        };
        grid.Add(title);
        if (Trailing is { } trailing)
        {
            (trailing.Parent as Layout)?.Remove(trailing);
            grid.Add(trailing, 1);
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
public sealed class ListRow : VfComponent
{
    public static readonly BindableProperty IconSourceProperty = Prop<ListRow, string>(nameof(IconSource));
    public static readonly BindableProperty TitleProperty = Prop<ListRow, string>(nameof(Title), string.Empty);
    public static readonly BindableProperty BadgeCountProperty = Prop<ListRow, int>(nameof(BadgeCount));
    public static readonly BindableProperty CommandProperty = Prop<ListRow, ICommand>(nameof(Command));
    public static readonly BindableProperty CommandParameterProperty = Prop<ListRow, object>(nameof(CommandParameter));

    public string? IconSource { get => (string?)GetValue(IconSourceProperty); set => SetValue(IconSourceProperty, value); }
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
        grid.Add(Icon("ic_chevron.png", 16), 3);

        var description = BadgeCount > 0 ? $"{Title}, {BadgeCount} mục cần làm" : Title;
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
public sealed class VfIconButton : VfComponent
{
    public static readonly BindableProperty IconSourceProperty = Prop<VfIconButton, string>(nameof(IconSource), "ic_settings.png");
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

        var button = Tappable(content, BadgeCount > 0 ? $"{Description}, {BadgeCount} mục mới" : Description, () =>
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
