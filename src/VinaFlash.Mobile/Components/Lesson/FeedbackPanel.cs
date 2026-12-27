using System.Windows.Input;
using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components;

/// <summary>Nội dung bảng phản hồi của một câu vừa chấm.</summary>
public sealed record AnswerReport(
    AnswerOutcome Outcome,
    ComboStep Combo,
    string Title,
    string Message = "",
    string Explanation = "",
    IReadOnlyList<(string Word, bool Differs)>? Marks = null,
    int EnergyWon = 0);

/// <summary>Bảng phản hồi ở đáy bài học: tràn hai mép, một màu theo kết quả, nút đi tiếp cùng màu.</summary>
public sealed class FeedbackPanel : ContentView
{
    private const double OneFrame = 17;
    private const string TickShape = "M4,13 L10,19 L20,6";
    private const string CrossShape = "M6,6 L18,18 M18,6 L6,18";
    private const string AlmostShape = "M4,14 C8,8 12,8 12,12 C12,16 16,16 20,10";

    private readonly Border _box;
    private readonly PetalCrest _petals = new();
    private readonly GraphicsView _crest;
    private readonly Border _badge;
    private readonly Microsoft.Maui.Controls.Shapes.Path _icon;
    private readonly Label _title;
    private readonly Label _message;
    private readonly Label _explanation;
    private readonly PrimaryButton _continue;
    private readonly ContentView _mascotSlot = new() { VerticalOptions = LayoutOptions.End, InputTransparent = true };
    private readonly OutlinedButton _why = new() { Text = AppStrings.ViSaoSai, IsVisible = false };
    private FlashyView? _flashy;
    private AnswerOutcome _outcome;

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(FeedbackPanel),
        propertyChanged: (b, _, value) => ((FeedbackPanel)b)._continue.Command = (ICommand?)value);

    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public FeedbackPanel()
    {
        IsVisible = false;
        _icon = new Microsoft.Maui.Controls.Shapes.Path
        {
            Stroke = new SolidColorBrush(ThemeTokenHelper.Get("OnColor")), StrokeThickness = 4,
            StrokeLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            WidthRequest = 24, HeightRequest = 24, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center
        };
        _badge = new Border { Content = _icon, WidthRequest = 36, HeightRequest = 36, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusRound }, VerticalOptions = LayoutOptions.Center };
        _title = Line("VfHeading");
        SemanticProperties.SetHeadingLevel(_title, SemanticHeadingLevel.Level2);
        _title.VerticalOptions = LayoutOptions.Center;
        _message = Line("VfBody");
        _explanation = Line("VfCaption");
        _continue = new PrimaryButton { Text = AppStrings.Continue };

        // Lưới chứ không phải hàng ngang: chữ to thì tiêu đề xuống dòng thay vì tràn khỏi màn hình
        var head = new Grid { ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
        head.Add(_badge);
        head.Add(_title, 1);
        var text = new VerticalStackLayout { Spacing = DesignTokens.Space8, VerticalOptions = LayoutOptions.Center, Children = { head, _message, _explanation } };
        var top = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = DesignTokens.Space8 };
        top.Add(text);
        top.Add(_mascotSlot, 1);
        _box = new Border
        {
            StrokeThickness = 0,
            Padding = new Thickness(DesignTokens.Space16, DesignTokens.Space16, DesignTokens.Space16, DesignTokens.Space16),
            Content = new VerticalStackLayout { Spacing = DesignTokens.Space16, Children = { top, _why, _continue } }
        };
        // Dải vẽ nằm phía trên bảng, đè lên phần bài tập chứ không đẩy nó lên
        _crest = new GraphicsView { Drawable = _petals, HeightRequest = PetalCrest.Room, Margin = new Thickness(0, -PetalCrest.Room, 0, 0), VerticalOptions = LayoutOptions.Start, InputTransparent = true };
        AutomationProperties.SetIsInAccessibleTree(_crest, false);
        Content = new Grid { Children = { _box, _crest } };
        this.OnDesignThemeChanged(Paint);
    }

    /// <summary>Có thì câu sai có thêm nút hỏi vì sao; không có quyền thì nút không hiện, không mời mua giữa bài.</summary>
    public Func<Task>? AskWhy { get; set; }

    public async Task ShowAsync(AnswerReport report)
    {
        _why.IsVisible = AskWhy is not null && report.Outcome == AnswerOutcome.Wrong;
        _why.Command = AskWhy is null ? null : Safely.Command(AskWhy);
        _outcome = report.Outcome;
        _icon.Data = (Geometry?)new PathGeometryConverter().ConvertFromInvariantString(report.Outcome switch
        {
            AnswerOutcome.Correct => TickShape,
            AnswerOutcome.Almost => AlmostShape,
            _ => CrossShape
        });
        _title.Text = report.Title;
        Fill(_message, report.Message, report.Marks);
        string gift = report.EnergyWon > 0 ? string.Format(AppStrings.ThemNangLuongFormat, report.EnergyWon) : string.Empty;
        _explanation.Text = string.Join("\n", new[] { gift, report.Explanation }.Where(t => t.Length > 0));
        _explanation.IsVisible = _explanation.Text.Length > 0;
        Paint();
        CoverBottomEdge();

        // Chỉ khi sai Flashy mới ló ra động viên, để câu đúng đi thật nhanh
        bool cheerUp = report.Outcome == AnswerOutcome.Wrong;
        _mascotSlot.IsVisible = cheerUp;
        if (cheerUp) _mascotSlot.Content ??= _flashy = new FlashyView(76);

        Opacity = 0;
        IsVisible = true;
        await Motion.Delay(OneFrame); // khung hình đầu để chữ mới xếp xong chỗ
        if (!IsVisible) return;
        Opacity = 1;
        if (cheerUp) _ = _flashy!.PlayAsync(FlashyMood.Encourage);
        _ = Motion.PopIn(_badge);
        if (report.Outcome == AnswerOutcome.Correct) _ = BloomAsync();
        await Motion.SlideUp(this, 160, cheerUp ? MotionTokens.PanelWrong : MotionTokens.PanelRight);
    }

    /// <summary>iPhone và iPad chừa một dải ở đáy cho thanh cử chỉ: kéo màu của bảng xuống hết dải đó, chữ và nút giữ nguyên chỗ.</summary>
    private void CoverBottomEdge()
    {
#if VF_APPLE
        double edge = Platforms.Apple.Screen.SafeArea.Bottom;
        _box.Margin = new Thickness(0, 0, 0, -edge);
        _box.Padding = new Thickness(DesignTokens.Space16, DesignTokens.Space16, DesignTokens.Space16, DesignTokens.Space16 + edge);
#endif
    }

    public void Hide()
    {
        IsVisible = false;
        Motion.Stop(_crest, "bloom");
    }

    /// <summary>Trả lời đúng: mép bảng nở thành hàng cánh sen rồi thu lại.</summary>
    private Task BloomAsync() => Motion.RunAsync(_crest, "bloom", 760, t =>
    {
        _petals.Progress = t;
        _crest.Invalidate();
    }, Easing.Linear);

    private static void Fill(Label label, string message, IReadOnlyList<(string Word, bool Differs)>? marks)
    {
        label.IsVisible = message.Length > 0 || marks is { Count: > 0 };
        if (marks is null)
        {
            label.FormattedText = null;
            label.Text = message;
            return;
        }

        // Android không truyền phông của nhãn xuống từng đoạn, phải ghi rõ
        var text = new FormattedString();
        text.Spans.Add(new Span { Text = $"{AppStrings.DapAnChuan}: ", FontFamily = "NunitoSemiBold" });
        foreach (var (word, differs) in marks)
        {
            text.Spans.Add(new Span
            {
                Text = word,
                FontFamily = differs ? "NunitoExtraBold" : "NunitoSemiBold",
                TextDecorations = differs ? TextDecorations.Underline : TextDecorations.None
            });
            text.Spans.Add(new Span { Text = " ", FontFamily = "NunitoSemiBold" });
        }

        label.FormattedText = text;
    }

    private void Paint()
    {
        var tone = _outcome switch { AnswerOutcome.Correct => ComponentTone.Success, AnswerOutcome.Almost => ComponentTone.Warning, _ => ComponentTone.Error };
        var (soft, strong, border) = ThemeTokenHelper.GetTonePalette(tone);
        _box.BackgroundColor = soft;
        _badge.BackgroundColor = border;
        (_petals.Fill, _petals.Edge) = (soft, border);
        _title.TextColor = strong;
        _message.TextColor = _explanation.TextColor = ThemeTokenHelper.Themed("TextPrimary");
        _continue.Tone = _why.Tone = tone;
    }

    private static Label Line(string style)
    {
        var label = new Label();
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }
}
