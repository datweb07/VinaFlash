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
    // Mỗi chương gặp Flashy ở một dáng khác
    private static readonly FlashyMood[] RoadMoods = [FlashyMood.Idle, FlashyMood.Read, FlashyMood.Listen, FlashyMood.Think, FlashyMood.Fly, FlashyMood.Sleep];
    private const double NodeSize = 96;


    private readonly LearnViewModel _viewModel;
    private readonly Func<RoadItem, View> _popup;
    private readonly Action<RoadCell> _opened;
    private VerticalStackLayout? _stack;
    private View? _popover;
    private View? _hint;
    private readonly List<Border> _dots = [];
    private Func<Task>? _unlock;
    private Color? _builtWith; // màu của chế độ sáng/tối lúc dựng ô

    /// <param name="viewModel">Biết bài nào đang chờ diễn cảnh mở khóa.</param>
    /// <param name="popup">Dựng ruột khung nhỏ cho một nút.</param>
    /// <param name="opened">Báo cho trang để đóng khung khác và cuộn khung này vào tầm nhìn.</param>
    public RoadCell(LearnViewModel viewModel, Func<RoadItem, View> popup, Action<RoadCell> opened)
    {
        (_popup, _opened) = (popup, opened);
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
        _stack = null;
        _popover = _hint = null;
        var node = item.Node;
        if (node.Kind == RoadNodeKind.Unit) return Separator(node);

        var stack = _stack = new VerticalStackLayout { Spacing = 6, HorizontalOptions = LayoutOptions.Center, TranslationX = node.Offset };
        var pill = node.IsCurrent ? StartPill() : null;
        if (pill is not null) stack.Add(pill);
        stack.Add(node.Kind == RoadNodeKind.Chest ? Chest(item) : Node(item, pill));
        if (node.Kind != RoadNodeKind.Chest)
        {
            var title = new Label { Text = node.Title, FontFamily = "NunitoBold", FontSize = DesignTokens.FontCaption, HorizontalTextAlignment = TextAlignment.Center, MaximumWidthRequest = 144 };
            title.SetAppThemeColor(Label.TextColorProperty, ThemeTokenHelper.Get("TextSecondaryLight"), ThemeTokenHelper.Get("TextSecondaryDark"));
            stack.Add(title);
            if (node.IsSkipped)
            {
                title.Text = $"{node.Title}\n{AppStrings.BaiDuocBoQua}";
            }
        }

        var cell = new Grid { Padding = new Thickness(0, 9) };
        if (item.ShowMascot)
        {
            // Linh vật đứng phía đối diện hướng lệch của nút
            var side = node.Offset > 0 ? LayoutOptions.Start : LayoutOptions.End;
            // Chương lẻ mở đầu bằng Flashy, chương chẵn bằng một bạn đồng hành; bạn đứng cạnh bài đang học thì ngược lại để không gặp hai người giống nhau
            var cast = VinaFlash.Application.Characters.Cast.All;
            View friend = node.UnitNumber % 2 == 1 != (node.IsCurrent && node.Index > 1)
                ? new FlashyView(100, RoadMoods[(node.UnitNumber - 1) % RoadMoods.Length], canTap: true)
                : CastView.Friendly(cast[(node.UnitNumber / 2 + cast.Count - 1) % cast.Count], 104);
            (friend.HorizontalOptions, friend.VerticalOptions, friend.Margin) = (side, LayoutOptions.Center, new Thickness(16, 0));
            cell.Add(friend);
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
                BackgroundColor = node.IsUnlocked && !IsPending(node) ? ThemeTokenHelper.Get(node.UnitNumber % 2 == 1 ? "PrimaryLight" : "SecondaryLight") : ThemeTokenHelper.Themed("Border")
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

        // Nút sự kiện nổi ở góc trái rộng khoảng 90: chừa đều hai bên để không đè lên đường kẻ và tên chương
        var line = new Grid { Padding = new Thickness(EventBadge.Span, 20, EventBadge.Span, 8), ColumnSpacing = 12, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Star)] };
        var text = new Label { Text = RoadmapBuilder.ShortTitle(node.UnitTitle), FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontBody, HorizontalTextAlignment = TextAlignment.Center, MaximumWidthRequest = 150 };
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
        string tone = node.UnitNumber % 2 == 1 ? "Primary" : "Secondary";
        // Bài được bỏ qua: nền nhạt, viền và hình màu chương. Khác bài đã xong (đặc màu, dấu tích) và bài khóa (xám, ổ khóa)
        bool solid = node.IsUnlocked && !node.IsSkipped;
        Color face = Themed(solid ? $"{tone}Light" : null, "SurfaceElevated"), shadow = Themed(node.IsUnlocked ? $"{tone}{(solid ? "Shadow" : "")}Light" : null, "Border");
        var ink = solid ? ThemeTokenHelper.Get("OnColor") : node.IsSkipped ? ThemeTokenHelper.Get($"{tone}Light") : ThemeTokenHelper.Themed("TextMuted");
        var glyph = node.Kind == RoadNodeKind.Review ? VfGlyphs.Review : VfGlyphs.Of(LessonTopics.Of(node.Title));

        var holder = new Grid { WidthRequest = NodeSize, HeightRequest = NodeSize, HorizontalOptions = LayoutOptions.Center };

        Border? ring = null;
        if (node.IsCurrent)
        {
            ring = new Border
            {
                WidthRequest = 92,
                HeightRequest = 92,
                StrokeThickness = 4,
                StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusRound },
                Stroke = new SolidColorBrush(face),
                BackgroundColor = Colors.Transparent,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                InputTransparent = true
            };
            Motion.Breathe(ring, 1, 1.08, 0.5, 1500);
            holder.Add(ring);
        }

        // Đĩa dày: bóng đổ thấp hơn mặt 8dp, mặt có vệt sáng phía trên
        var body = new Grid { WidthRequest = 74, HeightRequest = 74, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true };
        var bottom = Disc(shadow, LayoutOptions.End);
        body.Add(bottom);
        var top = Disc(face, LayoutOptions.Start);
        var symbol = VfGlyphs.Draw(glyph, 32, ink);
        var layers = new Grid();
        if (solid)
        {
            layers.Add(new BoxView
            {
                WidthRequest = 26, HeightRequest = 6, CornerRadius = DesignTokens.RadiusLabel, Rotation = -24, Opacity = 0.45,
                Color = ThemeTokenHelper.Get("OnColor"), HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(11, 12, 0, 0)
            });
        }

        layers.Add(symbol);
        top.Content = layers;
        body.Add(top);
        holder.Add(body);

        // Trạng thái nói bằng huy hiệu nhỏ ở góc, để hình chủ đề luôn còn đó
        View? padlock = null;
        if (!node.IsUnlocked) holder.Add(padlock = Corner(VfGlyphs.Lock, "TextMuted", "Border"));
        else if (node.IsCompleted) holder.Add(Corner(VfGlyphs.Check, null, "Canvas"));

        AddTap(holder, item, top,
            $"{node.Title}, {(node.IsCompleted ? AppStrings.DaXong : node.IsCurrent ? AppStrings.BaiDangHoc : node.IsSkipped ? AppStrings.BaiDuocBoQua : node.IsUnlocked ? AppStrings.DaMo : AppStrings.DangKhoa)}",
            padlock ?? symbol);
        if (IsPending(node)) PrepareUnlock();
        return holder;

        void PrepareUnlock()
        {
            Color lockedFace = ThemeTokenHelper.Themed("SurfaceElevated"), lockedShadow = ThemeTokenHelper.Themed("Border"), muted = ThemeTokenHelper.Themed("TextMuted");
            var badge = Corner(VfGlyphs.Lock, "TextMuted", "Border");
            holder.Insert(holder.Count - 1, badge);
            symbol.Fill = new SolidColorBrush(muted);
            (top.BackgroundColor, bottom.BackgroundColor) = (lockedFace, lockedShadow);
            if (ring is not null) ring.IsVisible = false;
            if (pill is not null) pill.Opacity = 0;

            _unlock = async () =>
            {
                var services = IPlatformApplication.Current!.Services;
                foreach (var dot in _dots.ToArray())
                {
                    _ = Motion.Tint(dot, "tint", dot.BackgroundColor, face, c => dot.BackgroundColor = c);
                    _ = Motion.Pulse(dot, 1.6);
                    await Motion.Delay(110);
                }

                await Motion.Shake(badge, 4, 3, MotionTokens.Standard);
                services.GetService<ISoundEffectService>()?.Play(SoundEffect.WordSnap);
                services.GetService<IHapticFeedbackService>()?.Play(HapticEffect.Success);
                _ = Motion.FlyTo(badge, 24, -56, bend: -24, endScale: 0.7, milliseconds: MotionTokens.Emphasis);
                _ = Motion.Fade(badge, 0, MotionTokens.Emphasis);
                _ = Motion.Tint(top, "tint", lockedFace, face, c => top.BackgroundColor = c, MotionTokens.Standard);
                _ = Motion.Tint(bottom, "tint", lockedShadow, shadow, c => bottom.BackgroundColor = c, MotionTokens.Standard);
                symbol.Fill = new SolidColorBrush(ink);
                _ = Motion.PopIn(symbol);
                await Motion.Pulse(body, 1.22, MotionTokens.Emphasis);
                if (ring is not null) ring.IsVisible = true;
                if (pill is not null) await Motion.PopIn(pill);
            };
        }

        static Color Themed(string? fixedKey, string themedKey) => fixedKey is null ? ThemeTokenHelper.Themed(themedKey) : ThemeTokenHelper.Get(fixedKey);

        static Border Corner(string glyph, string? ink, string rim) => new()
        {
            WidthRequest = 28,
            HeightRequest = 28,
            StrokeThickness = 2,
            Stroke = new SolidColorBrush(ThemeTokenHelper.Themed(rim)),
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusRound },
            BackgroundColor = ink is null ? ThemeTokenHelper.Get("GoldLight") : ThemeTokenHelper.Themed("Canvas"),
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.End,
            InputTransparent = true,
            Content = VfGlyphs.Draw(glyph, 15, ink is null ? ThemeTokenHelper.Get("OnGold") : ThemeTokenHelper.Themed(ink))
        };

        static Border Disc(Color color, LayoutOptions vertical) => new()
        {
            WidthRequest = 74,
            HeightRequest = 66,
            VerticalOptions = vertical,
            BackgroundColor = color,
            StrokeThickness = 0,
            StrokeShape = new Ellipse()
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
            live.Loop("idle_ready", rests: true);
            Motion.WiggleLoop(live, 4);
            image = live;
        }
        else
        {
            image = new Image { Source = item.ChestOpened ? VfIcons.ChestOpened : VfIcons.ChestLocked, WidthRequest = 76, HeightRequest = 76 };
        }

        image.HorizontalOptions = image.VerticalOptions = LayoutOptions.Center;
        var holder = new Grid { WidthRequest = 86, HeightRequest = 86, HorizontalOptions = LayoutOptions.Center, Children = { image } };
        var slot = new ContentView { Content = holder };
        AddTap(holder, item, slot,
            item.ChestOpened ? AppStrings.RuongDaMo : ready ? AppStrings.RuongSanSang : AppStrings.RuongDangKhoa, image);
        return slot;
    }

    /// <summary>Nút trong suốt phủ lên trên: nhận chạm ổn định trong danh sách cuộn và báo lúc nhấn, lúc thả.</summary>
    private void AddTap(Grid holder, RoadItem item, VisualElement face, string description, VisualElement symbol)
    {
        var button = new Button
        {
            BackgroundColor = Colors.Transparent,
            BorderWidth = 0,
            CornerRadius = (int)DesignTokens.RadiusRound,
            WidthRequest = NodeSize,
            HeightRequest = NodeSize,
            Command = new Command(() =>
            {
                if (item.Node.IsUnlocked) TogglePopover(item);
                else _ = RefuseAsync(item, symbol);
            })
        };
        PressBehavior.Attach(button, face, () => 7);
        SemanticProperties.SetDescription(button, description);
        holder.Add(button);
    }

    /// <summary>Chạm nút đang khóa: ổ khóa lắc và một nhãn nhỏ nói cần làm gì, không mở bảng chắn cả màn hình.</summary>
    private async Task RefuseAsync(RoadItem item, VisualElement symbol)
    {
        if (Content is not Grid cell || _hint is not null) return;
        var text = item.Node.LockedHint ?? AppStrings.BaiNayChuaMo;
        var label = new Label { Text = text, FontFamily = "NunitoBold", FontSize = DesignTokens.FontCaption, HorizontalTextAlignment = TextAlignment.Center, TextColor = ThemeTokenHelper.Themed("Canvas") };
        var hint = _hint = new Border
        {
            Content = label,
            Padding = new Thickness(12, 8),
            MaximumWidthRequest = 240,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusSmall },
            BackgroundColor = ThemeTokenHelper.Themed("TextPrimary"),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            TranslationX = item.Node.Offset,
            ZIndex = 5,
            InputTransparent = true
        };
        if (cell.RowDefinitions.Count > 0) Grid.SetRowSpan(hint, 2);
        cell.Add(hint);
        SemanticScreenReader.Announce(text);
        var services = IPlatformApplication.Current!.Services;
        services.GetService<ISoundEffectService>()?.Play(SoundEffect.Locked);
        services.GetService<IHapticFeedbackService>()?.Play(HapticEffect.Error);
        _ = Motion.PopIn(hint, 0.8);
        await Motion.Shake(symbol, 5, 3);
        await Motion.Delay(2200);
        await Motion.Fade(hint, 0);
        cell.Remove(hint);
        if (_hint == hint) _hint = null;
    }

    /// <summary>Khung nhỏ có mũi tên mọc ra ngay dưới nút, nên người học không rời mắt khỏi lộ trình.</summary>
    private void TogglePopover(RoadItem item)
    {
        if (_popover is not null)
        {
            ClosePopover();
            return;
        }

        if (_stack is null) return;
        var arrow = new Polygon
        {
            Points = [new Point(0, 12), new Point(12, 0), new Point(24, 12)],
            Fill = new SolidColorBrush(ThemeTokenHelper.Themed("SurfaceElevated")),
            HorizontalOptions = LayoutOptions.Center,
            WidthRequest = 24,
            HeightRequest = 12
        };
        var card = new Border
        {
            Content = _popup(item),
            Padding = new Thickness(DesignTokens.Space16),
            WidthRequest = 280,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard },
            BackgroundColor = ThemeTokenHelper.Themed("SurfaceElevated"),
            // Nút lệch sang bên thì khung lùi lại để không tràn mép màn hình
            TranslationX = -item.Node.Offset * 0.55
        };
        _popover = new VerticalStackLayout { Children = { arrow, card }, AnchorY = 0 };
        _stack.Add(_popover);
        _opened(this);
        _ = Motion.PopIn(_popover, 0.85, milliseconds: MotionTokens.Popover);
    }

    /// <summary>Đang mở khung nhỏ của mục nào; null nếu không mở.</summary>
    public RoadItem? OpenItem => _popover is null ? null : BindingContext as RoadItem;

    public void ClosePopover()
    {
        if (_popover is not { } open) return;
        _popover = null;
        _stack?.Remove(open);
    }
}
