using VinaFlash.Mobile.Resources.Strings;
using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Ô của lộ trình: nút bài 3D, vòng ngoài "nhịp thở" ở bài đang học, linh vật bên cạnh, rương cuối chương.
/// </summary>
public sealed class RoadCell : ContentView
{
    private const string Pulse = "RoadPulse";
    private const string PlayIcon = "M8,5.14V19.14L19,12.14L8,5.14Z";
    private const string CheckIcon = "M9,16.17L4.83,12L3.41,13.41L9,19L21,7L19.59,5.59L9,16.17Z";
    private const string StarIcon = "M12,17.27L18.18,21L16.54,13.97L22,9.24L14.81,8.62L12,2L9.19,8.62L2,9.24L7.45,13.97L5.82,21L12,17.27Z";
    private const string LockIcon = "M12,17A2,2 0 0,0 14,15C14,13.89 13.1,13 12,13A2,2 0 0,0 10,15A2,2 0 0,0 12,17M18,8A2,2 0 0,1 20,10V20A2,2 0 0,1 18,22H6A2,2 0 0,1 4,20V10C4,8.89 4.9,8 6,8H7V6A5,5 0 0,1 12,1A5,5 0 0,1 17,6V8H18M12,3A3,3 0 0,0 9,6V8H15V6A3,3 0 0,0 12,3Z";

    private readonly LearnViewModel _viewModel;

    public RoadCell(LearnViewModel viewModel) => _viewModel = viewModel;

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        Content = BindingContext is RoadItem item ? Build(item) : null;
    }

    private View Build(RoadItem item)
    {
        var node = item.Node;
        if (node.Kind == RoadNodeKind.Unit) return Separator(node);

        var stack = new VerticalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center, TranslationX = node.Offset };
        if (node.IsCurrent) stack.Add(StartPill());
        stack.Add(node.Kind == RoadNodeKind.Chest ? Chest(item) : Node(item));
        if (node.Kind != RoadNodeKind.Chest)
        {
            var title = new Label { Text = node.Title, FontFamily = "NunitoBold", FontSize = 13, HorizontalTextAlignment = TextAlignment.Center, MaximumWidthRequest = 144 };
            title.SetAppThemeColor(Label.TextColorProperty, ThemeTokenHelper.Get("TextSecondaryLight"), ThemeTokenHelper.Get("TextSecondaryDark"));
            stack.Add(title);
        }

        var cell = new Grid { Padding = new Thickness(0, 9) };
        if (item.ShowMascot)
        {
            // Linh vật đứng phía đối diện hướng lệch của nút
            cell.Add(new HeroIllustrationView
            {
                Kind = HeroIllustrationKind.Flashy,
                WidthRequest = 104,
                HeightRequest = 98,
                HorizontalOptions = node.Offset > 0 ? LayoutOptions.Start : LayoutOptions.End,
                VerticalOptions = LayoutOptions.Center,
                Margin = new Thickness(16, 0),
                InputTransparent = true
            });
        }

        cell.Add(stack);
        return cell;
    }

    private static View Separator(RoadNode node)
    {
        // Chương đầu đã có banner dính phía trên
        if (node.UnitNumber == 1) return new BoxView { HeightRequest = 12, Color = Colors.Transparent };

        var line = new Grid { Padding = new Thickness(20, 20, 20, 8), ColumnSpacing = 12, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Star)] };
        var text = new Label { Text = RoadmapBuilder.ShortTitle(node.UnitTitle), FontFamily = "NunitoExtraBold", FontSize = 14, HorizontalTextAlignment = TextAlignment.Center, MaximumWidthRequest = 220 };
        text.SetAppThemeColor(Label.TextColorProperty, ThemeTokenHelper.Get("TextSecondaryLight"), ThemeTokenHelper.Get("TextSecondaryDark"));
        line.Add(Rule(), 0);
        line.Add(text, 1);
        line.Add(Rule(), 2);
        return line;

        static BoxView Rule() => new() { HeightRequest = 2, VerticalOptions = LayoutOptions.Center, Color = ThemeTokenHelper.Themed("Border") };
    }

    private static View StartPill()
    {
        var label = new Label { Text = AppStrings.BatDau, FontFamily = "NunitoExtraBold", FontSize = 12, CharacterSpacing = 0.8, TextColor = ThemeTokenHelper.Get("PrimaryShadowLight") };
        var pill = new Border
        {
            Content = label,
            Padding = new Thickness(12, 5),
            StrokeThickness = 2,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            HorizontalOptions = LayoutOptions.Center,
            Stroke = new SolidColorBrush(ThemeTokenHelper.Themed("Border"))
        };
        pill.SetAppThemeColor(BackgroundColorProperty, ThemeTokenHelper.Get("CanvasLight"), ThemeTokenHelper.Get("SurfaceElevatedDark"));
        return pill;
    }

    private View Node(RoadItem item)
    {
        var node = item.Node;
        var (face, shadow) = node.IsCompleted || node.IsCurrent ? ("PrimaryLight", "PrimaryShadowLight")
            : node.IsUnlocked ? ("SecondaryLight", "SecondaryShadowLight")
            : ("DisabledBgLight", "NodeLockedShadow");
        var icon = !node.IsUnlocked ? LockIcon
            : node.Kind == RoadNodeKind.Review ? StarIcon
            : node.IsCompleted ? CheckIcon
            : PlayIcon;

        var holder = new Grid { WidthRequest = 86, HeightRequest = 86, HorizontalOptions = LayoutOptions.Center };

        if (node.IsCurrent)
        {
            var ring = new Border
            {
                WidthRequest = 80,
                HeightRequest = 80,
                StrokeThickness = 3,
                StrokeShape = new RoundRectangle { CornerRadius = 40 },
                Stroke = new SolidColorBrush(ThemeTokenHelper.Get("PrimaryLight")),
                BackgroundColor = Colors.Transparent,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                InputTransparent = true
            };
            Breathe(ring);
            holder.Add(ring);
        }

        var body = new Grid { WidthRequest = 64, HeightRequest = 64, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true };
        body.Add(Disc(ThemeTokenHelper.Get(shadow), LayoutOptions.End));
        var top = Disc(ThemeTokenHelper.Get(face), LayoutOptions.Start);
        top.Content = new Microsoft.Maui.Controls.Shapes.Path
        {
            Data = (Geometry?)new PathGeometryConverter().ConvertFromInvariantString(icon),
            Fill = new SolidColorBrush(ThemeTokenHelper.Get(node.IsUnlocked ? "OnColor" : "TextMutedLight")),
            Aspect = Stretch.Uniform,
            WidthRequest = 24,
            HeightRequest = 24,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };
        body.Add(top);
        holder.Add(body);

        // Nhấn thì mặt nút lún xuống sát bóng đổ, thả ra thì nảy lên
        AddTap(holder, item,
            pressed => Press(top, pressed ? 6 : 0),
            $"{node.Title}, {(node.IsCompleted ? AppStrings.DaXong : node.IsCurrent ? AppStrings.BaiDangHoc : node.IsUnlocked ? AppStrings.DaMo : AppStrings.DangKhoa)}");
        return holder;

        static Border Disc(Color color, LayoutOptions vertical) => new()
        {
            WidthRequest = 64,
            HeightRequest = 58,
            VerticalOptions = vertical,
            BackgroundColor = color,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 30 }
        };
    }

    private View Chest(RoadItem item)
    {
        var node = item.Node;
        bool ready = node.IsCompleted && !item.ChestOpened;
        var image = new Image
        {
            Source = item.ChestOpened ? "chest_open.png" : ready ? "chest_ready.png" : "chest_locked.png",
            WidthRequest = 72,
            HeightRequest = 72,
            HorizontalOptions = LayoutOptions.Center
        };
        if (ready) Breathe(image);
        var holder = new Grid { WidthRequest = 86, HeightRequest = 86, HorizontalOptions = LayoutOptions.Center, Children = { image } };
        var slot = new ContentView { Content = holder };
        AddTap(holder, item,
            pressed => Press(slot, pressed ? 6 : 0),
            item.ChestOpened ? AppStrings.RuongDaMo : ready ? AppStrings.RuongSanSang : AppStrings.RuongDangKhoa);
        return slot;
    }

    /// <summary>Nút trong suốt phủ lên trên: nhận chạm ổn định trong danh sách cuộn và báo lúc nhấn, lúc thả.</summary>
    private void AddTap(Grid holder, RoadItem item, Action<bool> pressed, string description)
    {
        var button = new Button
        {
            BackgroundColor = Colors.Transparent,
            BorderWidth = 0,
            CornerRadius = 43,
            WidthRequest = 86,
            HeightRequest = 86,
            Command = _viewModel.TapCommand,
            CommandParameter = item
        };
        button.Pressed += (_, _) => pressed(true);
        button.Released += (_, _) => pressed(false);
        SemanticProperties.SetDescription(button, description);
        holder.Add(button);
    }

    private static void Press(VisualElement target, double offset)
    {
        // Lún xuống ngay lập tức; chỉ lúc nảy lên mới chuyển động
        target.AbortAnimation("TranslateTo");
        if (offset > 0) target.TranslationY = offset;
        else _ = target.TranslateToAsync(0, 0, 90, Easing.CubicOut);
    }

    /// <summary>Vòng phóng to thu nhỏ nhịp thở; tắt khi người dùng bật giảm chuyển động.</summary>
    private static void Breathe(VisualElement target)
    {
        if (IPlatformApplication.Current?.Services.GetService<IAppPreferencesService>()?.ReduceMotionEnabled == true) return;

        target.Loaded += (_, _) => new Animation
        {
            { 0.0, 0.5, new Animation(v => target.Scale = v, 0.94, 1.09, Easing.SinInOut) },
            { 0.5, 1.0, new Animation(v => target.Scale = v, 1.09, 0.94, Easing.SinInOut) },
            { 0.0, 0.5, new Animation(v => target.Opacity = v, 1.0, 0.6, Easing.SinInOut) },
            { 0.5, 1.0, new Animation(v => target.Opacity = v, 0.6, 1.0, Easing.SinInOut) }
        }.Commit(target, Pulse, rate: 16, length: 1500, repeat: () => target.IsLoaded);
        target.Unloaded += (_, _) => target.AbortAnimation(Pulse);
    }
}
