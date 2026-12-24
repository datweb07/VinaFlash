using VinaFlash.Mobile.Resources.Strings;
using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Ô của lộ trình: nút bài 3D, vòng ngoài "nhịp thở" ở bài đang học, linh vật bên cạnh, rương cuối chương.
/// </summary>
public sealed class RoadCell : ContentView
{
    private const string PlayIcon = "M8,5.14V19.14L19,12.14L8,5.14Z";
    private const string CheckIcon = "M9,16.17L4.83,12L3.41,13.41L9,19L21,7L19.59,5.59L9,16.17Z";
    private const string StarIcon = "M12,17.27L18.18,21L16.54,13.97L22,9.24L14.81,8.62L12,2L9.19,8.62L2,9.24L7.45,13.97L5.82,21L12,17.27Z";
    private const string LockIcon = "M12,17A2,2 0 0,0 14,15C14,13.89 13.1,13 12,13A2,2 0 0,0 10,15A2,2 0 0,0 12,17M18,8A2,2 0 0,1 20,10V20A2,2 0 0,1 18,22H6A2,2 0 0,1 4,20V10C4,8.89 4.9,8 6,8H7V6A5,5 0 0,1 12,1A5,5 0 0,1 17,6V8H18M12,3A3,3 0 0,0 9,6V8H15V6A3,3 0 0,0 12,3Z";

    private readonly LearnViewModel _viewModel;
    private readonly List<Border> _dots = [];
    private Func<Task>? _unlock;
    private Color? _builtWith; // màu của chế độ sáng/tối lúc dựng ô

    public RoadCell(LearnViewModel viewModel)
    {
        _viewModel = viewModel;
        this.OnDesignThemeChanged(() =>
        {
            if (_builtWith != ThemeTokenHelper.Themed("Border")) Rebuild();
        });
    }

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        Rebuild();
    }

    private void Rebuild()
    {
        _builtWith = ThemeTokenHelper.Themed("Border");
        Content = BindingContext is RoadItem item ? Build(item) : null;
    }

    /// <summary>Bài này vừa mở khóa và đang chờ diễn.</summary>
    public bool CanUnlock => _unlock is not null;

    /// <summary>Đường nối sáng dần, ổ khóa bật ra, nút đổi màu rồi nảy lên.</summary>
    public async Task UnlockAsync()
    {
        if (_unlock is not { } play) return;
        _unlock = null;
        await play();
    }

    private View Build(RoadItem item)
    {
        _dots.Clear();
        _unlock = null;
        var node = item.Node;
        if (node.Kind == RoadNodeKind.Unit) return Separator(node);

        var stack = new VerticalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center, TranslationX = node.Offset };
        var pill = node.IsCurrent ? StartPill() : null;
        if (pill is not null) stack.Add(pill);
        stack.Add(node.Kind == RoadNodeKind.Chest ? Chest(item) : Node(item, pill));
        if (node.Kind != RoadNodeKind.Chest)
        {
            var title = new Label { Text = node.Title, FontFamily = "NunitoBold", FontSize = DesignTokens.FontCaption, HorizontalTextAlignment = TextAlignment.Center, MaximumWidthRequest = 144 };
            title.SetAppThemeColor(Label.TextColorProperty, ThemeTokenHelper.Get("TextSecondaryLight"), ThemeTokenHelper.Get("TextSecondaryDark"));
            stack.Add(title);
        }

        var cell = new Grid { Padding = new Thickness(0, 9) };
        if (item.ShowMascot)
        {
            // Linh vật đứng phía đối diện hướng lệch của nút
            cell.Add(new FlashyView(100, canTap: true)
            {
                HorizontalOptions = node.Offset > 0 ? LayoutOptions.Start : LayoutOptions.End,
                VerticalOptions = LayoutOptions.Center,
                Margin = new Thickness(16, 0)
            });
        }

        if (item.From is { } from)
        {
            cell.RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto)];
            foreach (View view in cell.Children.Cast<View>()) Grid.SetRow(view, 1);
            cell.Add(stack, 0, 1);
            cell.Add(Path(from, node));
            return cell;
        }

        cell.Add(stack);
        return cell;
    }

    /// <summary>Ba chấm nối nút phía trên với nút này; đã đi tới đâu thì sáng tới đó.</summary>
    private Grid Path(double from, RoadNode node)
    {
        var path = new Grid { HeightRequest = 38, InputTransparent = true };
        for (int i = 0; i < 3; i++)
        {
            double t = (i + 1) / 4.0;
            var dot = new Border
            {
                WidthRequest = 8,
                HeightRequest = 8,
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusRound },
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Start,
                Margin = new Thickness(0, 2 + i * 12, 0, 0),
                TranslationX = from + (node.Offset - from) * t,
                BackgroundColor = node.IsUnlocked && !IsPending(node) ? ThemeTokenHelper.Get("PrimaryLight") : ThemeTokenHelper.Themed("Border")
            };
            _dots.Add(dot);
            path.Add(dot);
        }

        return path;
    }

    private bool IsPending(RoadNode node) => node.LessonId is { } id && id == _viewModel.PendingUnlock;

    private static View Separator(RoadNode node)
    {
        // Chương đầu đã có banner dính phía trên
        if (node.UnitNumber == 1) return new BoxView { HeightRequest = 12, Color = Colors.Transparent };

        var line = new Grid { Padding = new Thickness(20, 20, 20, 8), ColumnSpacing = 12, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Star)] };
        var text = new Label { Text = RoadmapBuilder.ShortTitle(node.UnitTitle), FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontBody, HorizontalTextAlignment = TextAlignment.Center, MaximumWidthRequest = 220 };
        text.SetAppThemeColor(Label.TextColorProperty, ThemeTokenHelper.Get("TextSecondaryLight"), ThemeTokenHelper.Get("TextSecondaryDark"));
        line.Add(Rule(), 0);
        line.Add(text, 1);
        line.Add(Rule(), 2);
        return line;

        static BoxView Rule() => new() { HeightRequest = 2, VerticalOptions = LayoutOptions.Center, Color = ThemeTokenHelper.Themed("Border") };
    }

    private static View StartPill()
    {
        var label = new Label { Text = AppStrings.BatDau, FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontCaption, CharacterSpacing = 0.8, TextColor = ThemeTokenHelper.Get("PrimaryShadowLight") };
        var pill = new Border
        {
            Content = label,
            Padding = new Thickness(12, 5),
            StrokeThickness = 2,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusSmall },
            HorizontalOptions = LayoutOptions.Center,
            Stroke = new SolidColorBrush(ThemeTokenHelper.Themed("Border"))
        };
        pill.SetAppThemeColor(BackgroundColorProperty, ThemeTokenHelper.Get("CanvasLight"), ThemeTokenHelper.Get("SurfaceElevatedDark"));
        return pill;
    }

    private View Node(RoadItem item, View? pill)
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

        Border? ring = null;
        if (node.IsCurrent)
        {
            ring = new Border
            {
                WidthRequest = 80,
                HeightRequest = 80,
                StrokeThickness = 3,
                StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusRound },
                Stroke = new SolidColorBrush(ThemeTokenHelper.Get("PrimaryLight")),
                BackgroundColor = Colors.Transparent,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                InputTransparent = true
            };
            Motion.Breathe(ring, 0.94, 1.09, 0.6, 1500);
            holder.Add(ring);
        }

        var body = new Grid { WidthRequest = 64, HeightRequest = 64, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true };
        var bottom = Disc(ThemeTokenHelper.Get(shadow), LayoutOptions.End);
        body.Add(bottom);
        var top = Disc(ThemeTokenHelper.Get(face), LayoutOptions.Start);
        var symbol = Symbol(icon, node.IsUnlocked ? "OnColor" : "TextMutedLight");
        top.Content = symbol;
        body.Add(top);
        holder.Add(body);

        // Nhấn thì mặt nút lún xuống sát bóng đổ, thả ra thì nảy lên
        AddTap(holder, item, top,
            $"{node.Title}, {(node.IsCompleted ? AppStrings.DaXong : node.IsCurrent ? AppStrings.BaiDangHoc : node.IsUnlocked ? AppStrings.DaMo : AppStrings.DangKhoa)}");
        if (IsPending(node)) PrepareUnlock();
        return holder;

        void PrepareUnlock()
        {
            Color lockedFace = ThemeTokenHelper.Get("DisabledBgLight"), lockedShadow = ThemeTokenHelper.Get("NodeLockedShadow");
            var padlock = Symbol(LockIcon, "TextMutedLight");
            // Ổ khóa nằm ngoài mặt nút để lúc bật ra không bị viền tròn cắt mất
            padlock.Margin = new Thickness(0, 0, 0, 6);
            body.Add(padlock);
            symbol.Opacity = 0;
            (top.BackgroundColor, bottom.BackgroundColor) = (lockedFace, lockedShadow);
            if (ring is not null) ring.IsVisible = false;
            if (pill is not null) pill.Opacity = 0;

            _unlock = async () =>
            {
                var services = IPlatformApplication.Current!.Services;
                var primary = ThemeTokenHelper.Get("PrimaryLight");
                foreach (var dot in _dots.ToArray())
                {
                    _ = Motion.Tint(dot, "tint", dot.BackgroundColor, primary, c => dot.BackgroundColor = c);
                    _ = Motion.Pulse(dot, 1.6);
                    await Motion.Delay(110);
                }

                await Motion.Shake(padlock, 4, 3, MotionTokens.Standard);
                services.GetService<ISoundEffectService>()?.Play(SoundEffect.WordSnap);
                services.GetService<IHapticFeedbackService>()?.Play(HapticEffect.Success);
                _ = Motion.FlyTo(padlock, 30, -46, bend: -24, endScale: 0.7, milliseconds: MotionTokens.Emphasis);
                _ = Motion.Fade(padlock, 0, MotionTokens.Emphasis);
                _ = Motion.Tint(top, "tint", lockedFace, ThemeTokenHelper.Get(face), c => top.BackgroundColor = c, MotionTokens.Standard);
                _ = Motion.Tint(bottom, "tint", lockedShadow, ThemeTokenHelper.Get(shadow), c => bottom.BackgroundColor = c, MotionTokens.Standard);
                _ = Motion.PopIn(symbol);
                await Motion.Pulse(body, 1.22, MotionTokens.Emphasis);
                if (ring is not null) ring.IsVisible = true;
                if (pill is not null) await Motion.PopIn(pill);
            };
        }

        static Microsoft.Maui.Controls.Shapes.Path Symbol(string icon, string color) => new()
        {
            Data = (Geometry?)new PathGeometryConverter().ConvertFromInvariantString(icon),
            Fill = new SolidColorBrush(ThemeTokenHelper.Get(color)),
            Aspect = Stretch.Uniform,
            WidthRequest = 24,
            HeightRequest = 24,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };

        static Border Disc(Color color, LayoutOptions vertical) => new()
        {
            WidthRequest = 64,
            HeightRequest = 58,
            VerticalOptions = vertical,
            BackgroundColor = color,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusRound }
        };
    }

    private View Chest(RoadItem item)
    {
        var node = item.Node;
        bool ready = node.IsCompleted && !item.ChestOpened;
        View image;
        if (ready)
        {
            // Chỉ rương nhận được mới cử động: nắp hé, ánh sáng lọt ra
            var live = new VfLottieView("chest") { WidthRequest = 86, HeightRequest = 86 };
            live.Loop("idle_ready");
            Motion.WiggleLoop(live, 4);
            image = live;
        }
        else
        {
            image = new Image { Source = item.ChestOpened ? "chest_open.png" : "chest_locked.png", WidthRequest = 76, HeightRequest = 76 };
        }

        image.HorizontalOptions = image.VerticalOptions = LayoutOptions.Center;
        var holder = new Grid { WidthRequest = 86, HeightRequest = 86, HorizontalOptions = LayoutOptions.Center, Children = { image } };
        var slot = new ContentView { Content = holder };
        AddTap(holder, item, slot,
            item.ChestOpened ? AppStrings.RuongDaMo : ready ? AppStrings.RuongSanSang : AppStrings.RuongDangKhoa);
        return slot;
    }

    /// <summary>Nút trong suốt phủ lên trên: nhận chạm ổn định trong danh sách cuộn và báo lúc nhấn, lúc thả.</summary>
    private void AddTap(Grid holder, RoadItem item, VisualElement face, string description)
    {
        var button = new Button
        {
            BackgroundColor = Colors.Transparent,
            BorderWidth = 0,
            CornerRadius = (int)DesignTokens.RadiusRound,
            WidthRequest = 86,
            HeightRequest = 86,
            Command = _viewModel.TapCommand,
            CommandParameter = item
        };
        PressBehavior.Attach(button, face, () => 6);
        SemanticProperties.SetDescription(button, description);
        holder.Add(button);
    }
}
