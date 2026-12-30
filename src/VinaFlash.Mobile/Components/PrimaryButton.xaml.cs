using System.Windows.Input;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components;

public partial class PrimaryButton : ContentView
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(PrimaryButton), string.Empty);

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(
        nameof(Command), typeof(ICommand), typeof(PrimaryButton));

    public static readonly BindableProperty CommandParameterProperty = BindableProperty.Create(
        nameof(CommandParameter), typeof(object), typeof(PrimaryButton));

    public static readonly BindableProperty IsLoadingProperty = BindableProperty.Create(
        nameof(IsLoading), typeof(bool), typeof(PrimaryButton), false,
        propertyChanged: (b, _, _) => ((PrimaryButton)b).UpdateVisualState());

    public static readonly BindableProperty ButtonEnabledProperty = BindableProperty.Create(
        nameof(ButtonEnabled), typeof(bool), typeof(PrimaryButton), true,
        propertyChanged: (b, _, _) => ((PrimaryButton)b).UpdateVisualState());

    public static readonly BindableProperty ToneProperty = BindableProperty.Create(
        nameof(Tone), typeof(ComponentTone), typeof(PrimaryButton), ComponentTone.Success,
        propertyChanged: (b, _, _) => ((PrimaryButton)b).UpdateVisualState());

    /// <summary>Nút quan trọng nhất trên màn hình: thỉnh thoảng có vệt sáng lướt qua.</summary>
    public static readonly BindableProperty IsShinyProperty = BindableProperty.Create(
        nameof(IsShiny), typeof(bool), typeof(PrimaryButton), false,
        propertyChanged: (b, _, _) => ((PrimaryButton)b).UpdateVisualState());

    public bool IsShiny
    {
        get => (bool)GetValue(IsShinyProperty);
        set => SetValue(IsShinyProperty, value);
    }

    private GlossLayer? _gloss;

    private void ShowGloss()
    {
        bool shine = IsShiny && EffectiveIsEnabled;
        if (_gloss is null)
        {
            if (!shine) return;
            _gloss = new GlossLayer { HeightRequest = 52, VerticalOptions = LayoutOptions.Start };
            ((Grid)Content).Add(_gloss);
            _gloss.Repeat();
        }

        _gloss.IsVisible = shine;
    }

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

    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    public bool ButtonEnabled
    {
        get => (bool)GetValue(ButtonEnabledProperty);
        set => SetValue(ButtonEnabledProperty, value);
    }

    public ComponentTone Tone
    {
        get => (ComponentTone)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    public bool EffectiveIsEnabled => ButtonEnabled && !IsLoading;

    public PrimaryButton()
    {
        InitializeComponent();
        InnerSemantics.Forward(this, InnerButton);
        PressBehavior.Attach(InnerButton, InnerButton, shadow: ShadowLayer);
        UpdateVisualState();
        this.OnDesignThemeChanged(UpdateVisualState, painted: true);
    }

    private bool _wasDisabled;

    private void UpdateVisualState()
    {
        OnPropertyChanged(nameof(EffectiveIsEnabled));
        ShowGloss();

        var (face, shadow, text) = ThemeTokenHelper.GetFilledButtonPalette(Tone);
        bool disabled = !ButtonEnabled;
        bool wakesUp = _wasDisabled && !disabled && !IsLoading && IsLoaded;
        _wasDisabled = disabled;

        // Đang tải vẫn giữ màu và bóng của nút, chỉ thay chữ bằng ba chấm
        ShadowLayer.IsVisible = !disabled;
        ShadowLayer.BackgroundColor = shadow;
        InnerButton.TextColor = disabled ? ThemeTokenHelper.Themed("TextMuted") : text;
        InnerButton.Text = IsLoading ? string.Empty : ButtonCase.Apply(Text);
        Dots.Color = InnerButton.TextColor;
        Dots.IsRunning = IsLoading;
        SemanticProperties.SetDescription(InnerButton, IsLoading ? AppStrings.Loading : Text);

        var target = disabled ? ThemeTokenHelper.Themed("DisabledBg") : face;
        if (wakesUp)
        {
            _ = Motion.Tint(InnerButton, "tint", InnerButton.BackgroundColor, target, c => InnerButton.BackgroundColor = c);
            _ = Motion.Pulse(this, 1.03);
            return;
        }

        Motion.Stop(InnerButton, "tint", settle: false);
        InnerButton.BackgroundColor = target;
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(Text) && InnerButton is not null && !IsLoading)
        {
            InnerButton.Text = ButtonCase.Apply(Text);
            SemanticProperties.SetDescription(InnerButton, Text);
        }
    }
}
