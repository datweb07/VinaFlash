using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

[ContentProperty(nameof(SheetContent))]
public partial class BottomSheet : ContentView
{
    public static readonly BindableProperty IsOpenProperty = BindableProperty.Create(
        nameof(IsOpen), typeof(bool), typeof(BottomSheet), false,
        propertyChanged: (b, _, newValue) => ((BottomSheet)b).ApplyOpenState((bool)newValue));

    public static readonly BindableProperty TitleProperty = BindableProperty.Create(
        nameof(Title), typeof(string), typeof(BottomSheet), string.Empty);

    public static readonly BindableProperty SubtitleProperty = BindableProperty.Create(
        nameof(Subtitle), typeof(string), typeof(BottomSheet), string.Empty);

    public static readonly BindableProperty ToneProperty = BindableProperty.Create(
        nameof(Tone), typeof(ComponentTone), typeof(BottomSheet), ComponentTone.Neutral,
        propertyChanged: (b, _, _) => ((BottomSheet)b).ApplyTone());

    public static readonly BindableProperty SheetContentProperty = BindableProperty.Create(
        nameof(SheetContent), typeof(View), typeof(BottomSheet),
        propertyChanged: (b, _, newValue) =>
        {
            if (b is BottomSheet sheet && sheet.SheetContentHost is not null)
            {
                sheet.SheetContentHost.Content = newValue as View;
            }
        });

    public static readonly BindableProperty DismissCommandProperty = BindableProperty.Create(
        nameof(DismissCommand), typeof(ICommand), typeof(BottomSheet));

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public ComponentTone Tone
    {
        get => (ComponentTone)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    public View? SheetContent
    {
        get => (View?)GetValue(SheetContentProperty);
        set => SetValue(SheetContentProperty, value);
    }

    public ICommand? DismissCommand
    {
        get => (ICommand?)GetValue(DismissCommandProperty);
        set => SetValue(DismissCommandProperty, value);
    }

    public BottomSheet()
    {
        InitializeComponent();
        IsVisible = false;
        InputTransparent = true;
        ApplyTone();
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += (_, _) => ApplyTone();
        }
    }

    private void ApplyOpenState(bool isOpen)
    {
        IsVisible = isOpen;
        InputTransparent = !isOpen;
        if (isOpen && SheetBorder is not null)
        {
            SheetBorder.TranslationY = 48;
            _ = SheetBorder.TranslateToAsync(0, 0, 180, Easing.CubicOut);
        }
    }

    private void ApplyTone()
    {
        var textPrimary = ThemeTokenHelper.GetColor("TextPrimaryLight", "TextPrimaryDark", Color.FromArgb("#4B4B4B"));
        if (Tone == ComponentTone.Neutral)
        {
            SheetBorder.BackgroundColor = ThemeTokenHelper.GetColor("SurfaceElevatedLight", "SurfaceElevatedDark", Color.FromArgb("#F7F7F7"));
            SheetBorder.Stroke = new SolidColorBrush(ThemeTokenHelper.GetColor("BorderLight", "BorderDark", Color.FromArgb("#E5E5E5")));
            TitleLabel.TextColor = textPrimary;
            return;
        }

        var (bg, _, border) = ThemeTokenHelper.GetTonePalette(Tone);
        SheetBorder.BackgroundColor = bg;
        SheetBorder.Stroke = new SolidColorBrush(border);
        TitleLabel.TextColor = textPrimary;
    }
}
