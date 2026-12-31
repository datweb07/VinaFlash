using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components;

/// <summary>Trang nào có khung xương trang đó: đúng số hàng, chỗ của ảnh đại diện, cúp và thẻ, nên nội dung thay vào không nhảy.</summary>
public enum PageShape
{
    Cards, League, Feed, Friends, Quests, Shop, Badges, Gifts, Event, Invite, Profile, Person, Stats, Skills, Library, Notifications, Character, Payment, Road
}

public static class PageBones
{
    /// <summary>Tải nhanh hơn mức này thì không hiện khung xương, để màn hình không chớp.</summary>
    public const int Patience = 200;

    public static View For(PageShape shape)
    {
        var page = new VerticalStackLayout { Spacing = DesignTokens.Space12, Padding = new Thickness(DesignTokens.Space20, DesignTokens.Space8), Opacity = 0, InputTransparent = true };
        foreach (var view in Parts(shape)) page.Add(view);
        SemanticProperties.SetDescription(page, AppStrings.Loading);
        long made = Environment.TickCount64;
        bool explained = false;
        page.Loaded += (_, _) =>
        {
            Safely.Run(AppearAsync);
            Safely.Run(ExplainSlowAsync);
        };
        return page;

        async Task AppearAsync()
        {
            // Máy yếu dựng trang đã lâu hơn mức chờ thì hiện ngay từ khung hình đầu, không để trang trống thêm nữa
            int left = Patience - (int)(Environment.TickCount64 - made);
            if (left <= 0)
            {
                page.Opacity = 1;
                return;
            }

            await Task.Delay(left);
            if (page.Parent is not null) await Motion.Fade(page, 1);
        }

        // Máy chủ ngủ có thể mất cả phút mới dậy: chờ lâu thì nói một câu để không tưởng app treo.
        // Câu nằm đầu khung vì khung dài hơn cửa sổ thì cuối khung bị khuất
        async Task ExplainSlowAsync()
        {
            await Task.Delay(TimeSpan.FromSeconds(6));
            if (!page.IsLoaded || !page.IsVisible || explained) return;
            explained = true;
            var note = new Label { Text = AppStrings.ChoThemChut, HorizontalTextAlignment = TextAlignment.Center, Opacity = 0 };
            note.SetDynamicResource(VisualElement.StyleProperty, "VfCaption");
            page.Insert(0, note);
            await Motion.Fade(note, 1);
        }
    }

    /// <summary>Vài hàng chờ ở cuối danh sách khi tải thêm.</summary>
    public static View Tail() => new VerticalStackLayout { Spacing = DesignTokens.Space12, Children = { Person(), Person() } };

    private static IEnumerable<View> Parts(PageShape shape) => shape switch
    {
        PageShape.League => [Middle(112, 112), Middle(160, 28), Middle(96, 16), .. Many(7, () => Person(rank: true))],
        PageShape.Feed => [Avatars(), Bar(120, 22), .. Many(5, Story)],
        PageShape.Friends => [.. Many(7, () => Person())],
        PageShape.Quests => [Box(148), Bar(160, 22), Box(64), Bar(160, 22), .. Many(3, () => Box(96))],
        PageShape.Shop => [Bar(180, 28), Bar(140, 22), .. Many(4, () => Card(Lead(48), button: true))],
        PageShape.Badges => [.. Many(4, () => Card(Lead(72), bar: true))],
        PageShape.Gifts => [.. Many(4, () => Card(Lead(48), button: true))],
        PageShape.Event => [Box(260), Bar(140, 28), Bar(180, 22), Box(120), Bar(180, 22), Box(140)],
        PageShape.Invite => [Middle(256, 256), Middle(140, 28), Middle(240, 16), Box(54), Box(54)],
        PageShape.Profile => [Middle(136, 136, round: true), Middle(120, 40), Middle(160, 26), Middle(200, 16), Box(56), Pair(96), Pair(96), Bar(120, 22), Avatars()],
        PageShape.Person => [Middle(156, 156, round: true), Middle(160, 26), Middle(120, 16), Pair(84), Pair(84), Box(54)],
        PageShape.Stats => [Middle(160, 32), Middle(168, 168), Middle(180, 26), Middle(240, 16), Box(54), Pair(96), Pair(96)],
        PageShape.Skills => [Middle(200, 22), Middle(120, 20), Middle(240, 240), Box(54), Bar(160, 22), .. Many(3, () => Box(72))],
        PageShape.Library => [Box(168), Bar(140, 22), .. Many(3, () => Box(116))],
        PageShape.Notifications => [Bar(180, 22), .. Many(6, Switch)],
        PageShape.Character => [Middle(176, 176, round: true), Middle(120, 20), Middle(200, 16), Box(48), Pair(84), Pair(84)],
        PageShape.Road => [Box(72), Stone(0), Stone(36), Stone(56), Stone(36), Stone(0)],
        PageShape.Payment => [Bar(180, 28), .. Many(3, () => Box(104)), Box(72)],
        _ => [.. Many(5, () => Box(88))]
    };

    private static IEnumerable<View> Many(int count, Func<View> make) => Enumerable.Range(0, count).Select(_ => make());

    private static SkeletonBox Box(double height) => new() { BoxHeight = height };

    private static SkeletonBox Bar(double width, double height) => new() { BoxHeight = height, WidthRequest = width, Radius = DesignTokens.RadiusLabel, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center };

    private static SkeletonBox Middle(double width, double height, bool round = false)
    {
        var bar = Bar(width, height);
        bar.HorizontalOptions = LayoutOptions.Center;
        if (round) bar.Radius = DesignTokens.RadiusRound;
        return bar;
    }

    /// <summary>Một nút bài trên đường học, lệch dần như đường thật.</summary>
    private static View Stone(double shift) =>
        new VerticalStackLayout { Spacing = DesignTokens.Space8, TranslationX = shift, Padding = new Thickness(0, DesignTokens.Space8), Children = { Middle(72, 66, round: true), Middle(120, 14) } };

    private static SkeletonBox Lead(double size, bool round = false)
    {
        var box = Bar(size, size);
        box.Radius = round ? DesignTokens.RadiusRound : DesignTokens.RadiusSmall;
        return box;
    }

    private static Grid Row(View lead, View middle, View? tail = null)
    {
        var row = new Grid { ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
        row.Add(lead);
        row.Add(middle, 1);
        if (tail is not null) row.Add(tail, 2);
        return row;
    }

    private static View Person(bool rank = false)
    {
        var row = Row(rank ? new HorizontalStackLayout { Spacing = DesignTokens.Space8, Children = { Bar(24, 20), Lead(48, round: true) } } : Lead(48, round: true), Bar(140, 18), Bar(56, 16));
        row.Padding = new Thickness(DesignTokens.Space12, DesignTokens.Space4);
        return row;
    }

    private static View Story() => new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { Person(), Box(64) } };

    private static View Card(View lead, bool bar = false, bool button = false)
    {
        var stack = new VerticalStackLayout { Spacing = DesignTokens.Space12, Padding = new Thickness(DesignTokens.Space16, DesignTokens.Space12) };
        stack.Add(Row(lead, new VerticalStackLayout { Spacing = DesignTokens.Space8, VerticalOptions = LayoutOptions.Center, Children = { Bar(150, 18), Bar(200, 14) } }));
        if (bar) stack.Add(Box(16));
        if (button) stack.Add(Box(54));
        return stack;
    }

    private static View Switch() => Row(Bar(170, 18), new Grid(), Bar(52, 30));

    private static View Pair(double height)
    {
        var row = new Grid { ColumnSpacing = DesignTokens.Space8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
        row.Add(Box(height));
        row.Add(Box(height), 1);
        return row;
    }

    private static View Avatars()
    {
        var row = new Grid();
        for (int i = 0; i < 5; i++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var dot = Lead(48, round: true);
            dot.HorizontalOptions = LayoutOptions.Center;
            row.Add(dot, i);
        }

        return row;
    }
}
