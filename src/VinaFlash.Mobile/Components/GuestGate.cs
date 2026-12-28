using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Trang của khách: thấy lờ mờ chính trang đó khi có dữ liệu, phía trước là lời mời riêng của trang.
/// Dữ liệu trong khung mờ là mẫu, không bấm được và trình đọc màn hình bỏ qua.
/// </summary>
public sealed class GuestGate : Grid
{
    public GuestGate(string title, string text, IEnumerable<View> peek, FlashyMood mood, Func<Task> signIn, Func<Task> signUp)
    {
        var rows = new VerticalStackLayout { Spacing = DesignTokens.Space12, Padding = new Thickness(DesignTokens.Space20, DesignTokens.Space8), InputTransparent = true, CascadeInputTransparent = true, Opacity = 0.55 };
        foreach (var row in peek) rows.Add(row);
        AutomationProperties.SetExcludedWithChildren(rows, true);
        Blur(rows);
        IsClippedToBounds = true;
        // Bọc trong khung cuộn khóa để nội dung dài bị cắt chứ không bị ép dẹt
        Add(new ScrollView { Content = rows, InputTransparent = true, CascadeInputTransparent = true, VerticalScrollBarVisibility = ScrollBarVisibility.Never });

        var flashy = new FlashyView(120, FlashyView.Rests(mood) ? mood : FlashyMood.Idle, canTap: true) { HorizontalOptions = LayoutOptions.Center };
        if (!FlashyView.Rests(mood)) flashy.Loaded += (_, _) => _ = flashy.PlayAsync(mood);
        var actions = new VerticalStackLayout
        {
            Spacing = DesignTokens.Space8,
            Children =
            {
                new PrimaryButton { Text = AppStrings.SignUp, Command = Safely.Command(async () => await signUp()) },
                new OutlinedButton { Text = AppStrings.DangNhap, Command = Safely.Command(async () => await signIn()) }
            }
        };
        var card = new SurfaceCard
        {
            IsElevated = true,
            Margin = new Thickness(DesignTokens.Space20, DesignTokens.Space8),
            VerticalOptions = LayoutOptions.Center,
            Content = new VerticalStackLayout { Spacing = DesignTokens.Space12, Children = { flashy, Line(title, "VfTitle"), Line(text, "VfBody"), actions } }
        };
        // Cửa sổ thấp thì cuộn được tới nút Đăng nhập ở cuối thẻ
        Add(new ScrollView { Content = card });
    }

    private static Label Line(string text, string style)
    {
        var label = new Label { Text = text, HorizontalTextAlignment = TextAlignment.Center };
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }

    private static void Blur(View view)
    {
#if ANDROID
        view.HandlerChanged += (_, _) =>
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(31) || view.Handler?.PlatformView is not Android.Views.View native) return;
            float radius = 5 * (native.Resources?.DisplayMetrics?.Density ?? 2);
            native.SetRenderEffect(Android.Graphics.RenderEffect.CreateBlurEffect(radius, radius, Android.Graphics.Shader.TileMode.Decal!));
        };
#endif
    }
}

/// <summary>Các hàng mẫu cho khung mờ của từng trang.</summary>
public static class GuestPeek
{
    private static string[] Names => AppStrings.TenMau.Split('|');

    public static IEnumerable<View> Quests()
    {
        string[] icons = [VfIcons.Xp, VfIcons.Learn, VfIcons.Streak, VfIcons.Chest];
        double[] done = [0.8, 0.5, 1, 0.3];
        return icons.Select((icon, i) => Card(Picture(icon, 48), new VerticalStackLayout
        {
            Spacing = DesignTokens.Space8, VerticalOptions = LayoutOptions.Center,
            Children = { Text(AppStrings.TabQuests, "VfHeading"), new VfProgressBar { Progress = done[i], Tone = ComponentTone.Warning } }
        }));
    }

    public static IEnumerable<View> League() => Enumerable.Range(0, 7).Select(i =>
        Card(Text((i + 1).ToString(), "VfHeading"), Person(i), Text($"{420 - i * 37} XP", "VfLabel")));

    public static IEnumerable<View> Friends() => Enumerable.Range(0, 5).Select(i =>
        Card(new AvatarView(AvatarDefaults.For(Names[i % Names.Length]), 56), new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Children = { Text(Names[i % Names.Length], "VfHeading"), Text(AppStrings.HoanThanhBaiHoc, "VfCaption") }
        }, Picture(VfIcons.Streak, 28)));

    public static IEnumerable<View> Shop()
    {
        var look = AvatarDefaults.For(Names[0]);
        View[] art = [new AvatarView(AvatarOutfit.Wear(look, "hat_conical_vn"), 64), new AvatarView(AvatarOutfit.Wear(look, "frame_golden_lotus"), 64), Picture(VfIcons.StreakFreeze, 56), Picture(VfIcons.Gift, 56)];
        return art.Select((view, i) => Card(view, Text(AppStrings.CuaHang, "VfHeading"), new HorizontalStackLayout { Spacing = DesignTokens.Space4, Children = { Picture(VfIcons.Coin, 24), Text($"{(i + 1) * 100}", "VfHeading") } }));
    }

    public static IEnumerable<View> Badges()
    {
        (MedalTier Tier, AchievementRuleType Rule)[] shown = [(MedalTier.Diamond, 0), (MedalTier.Gold, (AchievementRuleType)1), (MedalTier.Silver, (AchievementRuleType)2), (MedalTier.Bronze, (AchievementRuleType)3)];
        return shown.Select(s => Card(new MedalView(s.Tier, s.Rule, 72), new VerticalStackLayout
        {
            Spacing = DesignTokens.Space8, VerticalOptions = LayoutOptions.Center,
            Children = { Text(AppStrings.HuyHieu, "VfHeading"), new VfProgressBar { Progress = 0.6, Tone = ComponentTone.Accent } }
        }));
    }

    private static View Person(int i) => new HorizontalStackLayout
    {
        Spacing = DesignTokens.Space12,
        Children = { new AvatarView(AvatarDefaults.For(Names[i % Names.Length] + i / Names.Length), 40), Text(Names[i % Names.Length], "VfBody") }
    };

    private static Image Picture(string source, double size) => new() { Source = source, WidthRequest = size, HeightRequest = size, VerticalOptions = LayoutOptions.Center };

    private static Label Text(string text, string style)
    {
        var label = new Label { Text = text, VerticalOptions = LayoutOptions.Center };
        label.SetDynamicResource(VisualElement.StyleProperty, style);
        return label;
    }

    private static SurfaceCard Card(View leading, View middle, View? trailing = null)
    {
        var grid = new Grid { ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
        grid.Add(leading);
        grid.Add(middle, 1);
        if (trailing is not null) grid.Add(trailing, 2);
        return new SurfaceCard { Content = grid };
    }
}
