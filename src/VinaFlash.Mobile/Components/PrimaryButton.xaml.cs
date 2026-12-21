using System.Windows.Input;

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
        UpdateVisualState();
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += (_, _) => UpdateVisualState();
        }
    }

    private void OnButtonPressed(object? sender, EventArgs e)
    {
        if (EffectiveIsEnabled)
        {
            InnerButton.TranslationY = 4;
        }
    }

    private void OnButtonReleased(object? sender, EventArgs e)
    {
        InnerButton.TranslationY = 0;
    }

    private void UpdateVisualState()
    {
        OnPropertyChanged(nameof(EffectiveIsEnabled));

        if (!EffectiveIsEnabled)
        {
            InnerButton.BackgroundColor = ThemeTokenHelper.GetColor("DisabledBgLight", "DisabledBgDark", Color.FromArgb("#E5E5E5"));
            InnerButton.TextColor = ThemeTokenHelper.GetColor("TextMutedLight", "TextMutedDark", Color.FromArgb("#636363"));
            ShadowLayer.IsVisible = false;
            InnerButton.TranslationY = 0;
        }
        else
        {
            var (face, shadow, text) = ThemeTokenHelper.GetFilledButtonPalette(Tone);
            InnerButton.BackgroundColor = face;
            InnerButton.TextColor = text;
            ShadowLayer.BackgroundColor = shadow;
            ShadowLayer.IsVisible = true;
        }

        InnerButton.Text = IsLoading ? string.Empty : Text;
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(Text) && InnerButton is not null && !IsLoading)
        {
            InnerButton.Text = Text;
        }
    }
}
