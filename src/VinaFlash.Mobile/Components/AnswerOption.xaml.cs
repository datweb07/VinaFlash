using VinaFlash.Application.Services;
using VinaFlash.Mobile.Resources.Strings;
using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Ô lựa chọn đáp án chuẩn VinaFlash hỗ trợ 4 trạng thái: Default / Selected / Correct / Wrong.
/// </summary>
public partial class AnswerOption : ContentView
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(AnswerOption), string.Empty,
        propertyChanged: (b, _, _) =>
        {
            ((AnswerOption)b).Describe();
            ((AnswerOption)b).FitText();
        });

    public static readonly BindableProperty LeadingBadgeProperty = BindableProperty.Create(
        nameof(LeadingBadge), typeof(string), typeof(AnswerOption), string.Empty);

    public static readonly BindableProperty StateProperty = BindableProperty.Create(
        nameof(State), typeof(AnswerOptionState), typeof(AnswerOption), AnswerOptionState.Default,
        propertyChanged: (b, old, _) => ((AnswerOption)b).OnStateChanged((AnswerOptionState)old));

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(
        nameof(Command), typeof(ICommand), typeof(AnswerOption));

    public static readonly BindableProperty CommandParameterProperty = BindableProperty.Create(
        nameof(CommandParameter), typeof(object), typeof(AnswerOption));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string LeadingBadge
    {
        get => (string)GetValue(LeadingBadgeProperty);
        set => SetValue(LeadingBadgeProperty, value);
    }

    public AnswerOptionState State
    {
        get => (AnswerOptionState)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    public AnswerOption()
    {
        InitializeComponent();
        PressBehavior.Attach(TouchLayer, OptionBorder);
        SizeChanged += (_, _) => FitText();
        ApplyState();
        this.OnDesignThemeChanged(ApplyState, painted: true);
    }

    private Label? _ruler;

    /// <summary>Ô hẹp hoặc cỡ chữ hệ thống lớn: thu chữ vừa đủ để không từ nào bị ngắt đôi.</summary>
    private void FitText()
    {
        if (Width <= 0 || Handler is null || Text is not { Length: > 0 }) return;
        double room = Width - OptionBorder.Padding.HorizontalThickness - 2 * OptionBorder.StrokeThickness
            - (LeadingBadge.Length > 0 ? BadgeBorder.WidthRequest + DesignTokens.Space12 : 0) - (LeadingBadge.Length > 0 ? 0 : DesignTokens.Space32);
        if (_ruler is null)
        {
            _ruler = new Label { FontFamily = TextLabel.FontFamily, LineBreakMode = LineBreakMode.NoWrap, Opacity = 0, InputTransparent = true, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start };
            AutomationProperties.SetIsInAccessibleTree(_ruler, false);
            ((Grid)Content).Insert(0, _ruler);
        }

        _ruler.FontSize = DesignTokens.FontHeading;
        double widest = 0;
        foreach (string word in Text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            _ruler.Text = word;
            widest = Math.Max(widest, _ruler.Measure(double.PositiveInfinity, double.PositiveInfinity).Width);
        }

        _ruler.Text = string.Empty;
        TextLabel.FontSize = TextRoom.Fit(DesignTokens.FontHeading, widest, room);
    }

    private void Describe() => SemanticProperties.SetDescription(TouchLayer,
        StatusLabel.IsVisible ? $"{Text}, {StatusLabel.Text}"
        // Người dùng trình đọc màn hình Windows cũng cần biết mình vừa chọn ô nào trước khi bấm Kiểm tra
        : State == AnswerOptionState.Selected && OperatingSystem.IsWindows() ? Text + AppStrings.DangChon : Text);

    private void ApplyState()
    {
        PaintState();
        Describe();
        // Ô ghép cặp hẹp, không có chữ cái đầu ô: dấu tích và dấu chéo đã nói đủ, thêm chữ sẽ đẩy xuống dòng
        if (string.IsNullOrEmpty(LeadingBadge)) StatusLabel.IsVisible = false;
    }

    // Chiều dài nét tích chia cho bề dày nét, dư một chút: đơn vị của nét đứt.
    // Vẽ xong vẫn giữ nét đứt này vì MAUI sập khi StrokeDashArray là null
    private const double TickLength = 7;

    private void OnStateChanged(AnswerOptionState before)
    {
        ApplyState();
        if (State == AnswerOptionState.Wrong)
        {
            _ = Motion.Shake(this);
        }
        else if (State == AnswerOptionState.Correct)
        {
            // Chính ô mình chọn mới nhảy mừng; ô chỉ ra đáp án sau khi sai, hay cặp vừa nối, chỉ nhún nhẹ
            if (before == AnswerOptionState.Selected && LeadingBadge.Length > 0) _ = CelebrateAsync();
            else _ = Motion.Pulse(this, 1.03);
            _ = DrawTickAsync();
        }
    }

    private async Task CelebrateAsync()
    {
        await Motion.Hop(OptionBorder, 14, began: () =>
        {
            Slot.Opacity = Motion.Reduced ? 0 : 1;
            _ = Gloss.SweepAsync();
            _ = Twinkle.PlayAsync((Grid)Content, new Twinkle.Spot(0.98, 0.02, 18, 80), new Twinkle.Spot(0.03, 0.8, 13, 180));
        }, moved: y => Gloss.TranslationY = y);
        Slot.Opacity = 0;
    }

    /// <summary>Dấu tích tự vẽ từ đầu tới cuối nét, sau khi ô đã đổi màu một nhịp.</summary>
    private async Task DrawTickAsync()
    {
        CheckIcon.StrokeDashArray = [TickLength, TickLength];
        CheckIcon.StrokeDashOffset = TickLength;
        await Motion.Delay(60);
        await Motion.RunAsync(CheckIcon, "tick", MotionTokens.Standard, t => CheckIcon.StrokeDashOffset = TickLength * (1 - t));
    }

    private void PaintState()
    {
        // Ô đã nối xong không nhận chạm nữa
        InputTransparent = State == AnswerOptionState.Matched;
        SemanticProperties.SetHint(TouchLayer, State == AnswerOptionState.Matched ? AppStrings.DaNoiDung : string.Empty);
        var textPrimary = ThemeTokenHelper.Themed("TextPrimary");
        var borderDefault = ThemeTokenHelper.Themed("Border");
        var canvas = ThemeTokenHelper.Themed("Canvas");

        switch (State)
        {
            case AnswerOptionState.Selected:
            {
                var (bg, _, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Accent);
                OptionBorder.BackgroundColor = bg;
                OptionBorder.Stroke = new SolidColorBrush(border);
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = new SolidColorBrush(textPrimary);
                BadgeLabel.TextColor = textPrimary;
                TextLabel.TextColor = textPrimary;
                CheckIcon.IsVisible = false; // chỉ nền và viền xanh cho biết đang chọn
                WrongIcon.IsVisible = false;
                StatusLabel.IsVisible = false;
                break;
            }
            case AnswerOptionState.Correct:
            {
                var (bg, _, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Success);
                OptionBorder.BackgroundColor = bg;
                OptionBorder.Stroke = new SolidColorBrush(border);
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = new SolidColorBrush(textPrimary);
                BadgeLabel.TextColor = textPrimary;
                TextLabel.TextColor = textPrimary;
                CheckIcon.IsVisible = true;
                CheckIcon.Stroke = new SolidColorBrush(textPrimary);
                WrongIcon.IsVisible = false;
                StatusLabel.Text = AppStrings.Dung;
                StatusLabel.TextColor = textPrimary;
                StatusLabel.IsVisible = true;
                break;
            }
            case AnswerOptionState.Wrong:
            {
                var (bg, _, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Error);
                OptionBorder.BackgroundColor = bg;
                OptionBorder.Stroke = new SolidColorBrush(border);
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = new SolidColorBrush(textPrimary);
                BadgeLabel.TextColor = textPrimary;
                TextLabel.TextColor = textPrimary;
                CheckIcon.IsVisible = false;
                WrongIcon.IsVisible = true;
                WrongIcon.Fill = new SolidColorBrush(textPrimary);
                StatusLabel.Text = AppStrings.Sai;
                StatusLabel.TextColor = textPrimary;
                StatusLabel.IsVisible = true;
                break;
            }
            case AnswerOptionState.Matched:
            {
                var muted = ThemeTokenHelper.Themed("TextMuted");
                OptionBorder.BackgroundColor = ThemeTokenHelper.Themed("SurfaceElevated");
                OptionBorder.Stroke = new SolidColorBrush(borderDefault);
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = new SolidColorBrush(borderDefault);
                BadgeLabel.TextColor = muted;
                TextLabel.TextColor = muted;
                CheckIcon.IsVisible = false;
                WrongIcon.IsVisible = false;
                StatusLabel.IsVisible = false;
                break;
            }
            default:
            {
                OptionBorder.BackgroundColor = canvas;
                OptionBorder.Stroke = new SolidColorBrush(borderDefault);
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = new SolidColorBrush(borderDefault);
                BadgeLabel.TextColor = textPrimary;
                TextLabel.TextColor = textPrimary;
                CheckIcon.IsVisible = false;
                WrongIcon.IsVisible = false;
                StatusLabel.IsVisible = false;
                break;
            }
        }
    }
}
