using VinaFlash.Mobile.Resources.Strings;
using System.Windows.Input;
using VinaFlash.Application.Services;

namespace VinaFlash.Mobile.Components;

public partial class OutlinedButton : ContentView
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(OutlinedButton), string.Empty,
        propertyChanged: (b, _, _) => ((OutlinedButton)b).ApplyText());

    /// <summary>Chữ là nội dung bài học: hiện đúng như dữ liệu, không tự viết hoa như nhãn nút.</summary>
    public static readonly BindableProperty IsContentProperty = BindableProperty.Create(
        nameof(IsContent), typeof(bool), typeof(OutlinedButton), false,
        propertyChanged: (b, _, _) => ((OutlinedButton)b).ApplyText());

    public bool IsContent
    {
        get => (bool)GetValue(IsContentProperty);
        set => SetValue(IsContentProperty, value);
    }

    private void ApplyText()
    {
        InnerButton.Text = IsContent ? Text : ButtonCase.Apply(Text);
        SayChoice();
    }

    /// <summary>Đặt trong XAML cho nút thuộc nhóm chọn một có màu gắn theo dữ liệu, xem <see cref="Pick"/>.</summary>
    public static readonly BindableProperty IsChoiceProperty = BindableProperty.Create(
        nameof(IsChoice), typeof(bool), typeof(OutlinedButton), false,
        propertyChanged: (b, _, _) => ((OutlinedButton)b).SayChoice());

    public bool IsChoice
    {
        get => (bool)GetValue(IsChoiceProperty);
        set => SetValue(IsChoiceProperty, value);
    }

    private void SayChoice()
    {
        if (IsChoice && OperatingSystem.IsWindows()) SemanticProperties.SetDescription(this, Tone == ComponentTone.Neutral ? Text : Text + AppStrings.DangChon);
    }

    public static readonly BindableProperty IconSourceProperty = BindableProperty.Create(
        nameof(IconSource), typeof(ImageSource), typeof(OutlinedButton));

    public ImageSource? IconSource
    {
        get => (ImageSource?)GetValue(IconSourceProperty);
        set => SetValue(IconSourceProperty, value);
    }

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(
        nameof(Command), typeof(ICommand), typeof(OutlinedButton));

    public static readonly BindableProperty CommandParameterProperty = BindableProperty.Create(
        nameof(CommandParameter), typeof(object), typeof(OutlinedButton));

    public static readonly BindableProperty ToneProperty = BindableProperty.Create(
        nameof(Tone), typeof(ComponentTone), typeof(OutlinedButton), ComponentTone.Neutral,
        propertyChanged: (b, _, _) => ((OutlinedButton)b).ApplyAppearance());

    public static readonly BindableProperty IsTextOnlyProperty = BindableProperty.Create(
        nameof(IsTextOnly), typeof(bool), typeof(OutlinedButton), false,
        propertyChanged: (b, _, _) => ((OutlinedButton)b).ApplyAppearance());

    public static readonly BindableProperty IsCompactProperty = BindableProperty.Create(
        nameof(IsCompact), typeof(bool), typeof(OutlinedButton), false,
        propertyChanged: (b, _, _) => ((OutlinedButton)b).ApplyAppearance());

    public static readonly BindableProperty IsOnScrimProperty = BindableProperty.Create(
        nameof(IsOnScrim), typeof(bool), typeof(OutlinedButton), false,
        propertyChanged: (b, _, _) => ((OutlinedButton)b).ApplyAppearance());

    public event EventHandler? Clicked;

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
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

    public ComponentTone Tone
    {
        get => (ComponentTone)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    public bool IsTextOnly
    {
        get => (bool)GetValue(IsTextOnlyProperty);
        set => SetValue(IsTextOnlyProperty, value);
    }

    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    /// <summary>Nằm trên màn ăn mừng nền tối: chữ luôn sáng, kể cả khi app đang ở nền sáng.</summary>
    public bool IsOnScrim
    {
        get => (bool)GetValue(IsOnScrimProperty);
        set => SetValue(IsOnScrimProperty, value);
    }

    public OutlinedButton()
    {
        InitializeComponent();
        InnerButton.Clicked += (_, _) => Clicked?.Invoke(this, EventArgs.Empty);
        InnerSemantics.Forward(this, InnerButton);
        PressBehavior.Attach(InnerButton, InnerButton, () => IsCompact || IsTextOnly ? 2 : DesignTokens.SizePressDepth, ShadowLayer);
        ApplyAppearance();
        this.OnDesignThemeChanged(ApplyAppearance, painted: true);
    }

    /// <summary>Làm tròn lên: khung cha cắt phần lẻ của chiều rộng thì chữ cuối bị rớt.</summary>
    protected override Size MeasureOverride(double widthConstraint, double heightConstraint)
    {
        var size = base.MeasureOverride(widthConstraint, heightConstraint);
        return new Size(TextRoom.Widen(size.Width, widthConstraint), size.Height);
    }

    private void ApplyAppearance()
    {
        SayChoice();
        var canvas = ThemeTokenHelper.Themed("Canvas");
        var defaultBorder = ThemeTokenHelper.Themed("Border");
        var secondaryText = ThemeTokenHelper.Themed("SecondaryText");

        var (softBg, fg, toneBorder) = ThemeTokenHelper.GetTonePalette(Tone);

        if (Tone == ComponentTone.Neutral)
        {
            fg = IsOnScrim ? ThemeTokenHelper.Get("SecondaryTextDark") : secondaryText;
            toneBorder = defaultBorder;
        }

        int depth = IsTextOnly ? 0 : (IsCompact ? 2 : 4);
        double faceHeight = IsCompact ? 38 : 50;
        int radius = IsCompact ? 12 : 16;

        OuterGrid.HeightRequest = faceHeight + depth;
        InnerButton.HeightRequest = faceHeight;
        InnerButton.CornerRadius = radius;
        InnerButton.FontSize = IsCompact ? 13 : 16;
        InnerButton.CharacterSpacing = 0.2;
        InnerButton.Padding = IsCompact ? new Thickness(12, 0) : new Thickness(18, 0);

        InnerButton.TextColor = fg;
        InnerButton.BackgroundColor = IsTextOnly
            ? Colors.Transparent
            : (Tone == ComponentTone.Neutral ? canvas : (IsCompact ? softBg : canvas));
        InnerButton.BorderColor = IsTextOnly ? Colors.Transparent : toneBorder;
        InnerButton.BorderWidth = IsTextOnly ? 0 : 2;

        ShadowLayer.IsVisible = !IsTextOnly;
        ShadowLayer.HeightRequest = faceHeight;
        ShadowLayer.BackgroundColor = toneBorder;
        ShadowLayer.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(radius) };
    }

    /// <summary>Hàng bốn nút trở lên ở cửa sổ hẹp: bớt lề hai bên để chữ không bị cắt.</summary>
    public void Tighten()
    {
        if (OperatingSystem.IsWindows()) InnerButton.Padding = new Thickness(DesignTokens.Space4, 0);
    }

    /// <summary>Nút trong một nhóm chọn một: màu cho người nhìn, chữ "đang chọn" cho người nghe trình đọc màn hình.</summary>
    public void Pick(bool selected)
    {
        Tone = selected ? ComponentTone.Accent : ComponentTone.Neutral;
        SemanticProperties.SetDescription(this, selected ? Text + AppStrings.DangChon : Text);
    }
}
