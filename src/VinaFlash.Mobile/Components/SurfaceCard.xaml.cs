using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

[ContentProperty(nameof(CardContent))]
public partial class SurfaceCard : ContentView
{
    public static readonly BindableProperty CardContentProperty = BindableProperty.Create(
        nameof(CardContent), typeof(View), typeof(SurfaceCard));

    public static readonly BindableProperty CardPaddingProperty = BindableProperty.Create(
        nameof(CardPadding), typeof(Thickness), typeof(SurfaceCard), new Thickness(16));

    public static readonly BindableProperty TapCommandProperty = BindableProperty.Create(
        nameof(TapCommand), typeof(ICommand), typeof(SurfaceCard));

    public static readonly BindableProperty TapCommandParameterProperty = BindableProperty.Create(
        nameof(TapCommandParameter), typeof(object), typeof(SurfaceCard));

    public View? CardContent
    {
        get => (View?)GetValue(CardContentProperty);
        set => SetValue(CardContentProperty, value);
    }

    public Thickness CardPadding
    {
        get => (Thickness)GetValue(CardPaddingProperty);
        set => SetValue(CardPaddingProperty, value);
    }

    public ICommand? TapCommand
    {
        get => (ICommand?)GetValue(TapCommandProperty);
        set => SetValue(TapCommandProperty, value);
    }

    public object? TapCommandParameter
    {
        get => GetValue(TapCommandParameterProperty);
        set => SetValue(TapCommandParameterProperty, value);
    }

    public SurfaceCard()
    {
        InitializeComponent();
    }
}
