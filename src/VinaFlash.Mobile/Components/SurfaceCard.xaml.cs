using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

[ContentProperty(nameof(CardContent))]
public partial class SurfaceCard : ContentView
{
    public static readonly BindableProperty CardContentProperty = BindableProperty.Create(
        nameof(CardContent), typeof(View), typeof(SurfaceCard),
        propertyChanged: (b, _, newValue) =>
        {
            if (b is SurfaceCard card && card.CardBorder is not null)
            {
                card.CardBorder.Content = newValue as View;
            }
        });

    public static readonly BindableProperty CardPaddingProperty = BindableProperty.Create(
        nameof(CardPadding), typeof(Thickness), typeof(SurfaceCard), new Thickness(16));

    public static readonly BindableProperty TapCommandProperty = BindableProperty.Create(
        nameof(TapCommand), typeof(ICommand), typeof(SurfaceCard),
        propertyChanged: (b, _, _) => ((SurfaceCard)b).SyncTapGesture());

    public static readonly BindableProperty TapCommandParameterProperty = BindableProperty.Create(
        nameof(TapCommandParameter), typeof(object), typeof(SurfaceCard),
        propertyChanged: (b, _, _) => ((SurfaceCard)b).SyncTapGesture());

    private TapGestureRecognizer? _tapGesture;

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

    private void SyncTapGesture()
    {
        if (CardBorder is null) return;

        if (TapCommand is null)
        {
            if (_tapGesture is not null)
            {
                CardBorder.GestureRecognizers.Remove(_tapGesture);
                _tapGesture = null;
            }
            return;
        }

        if (_tapGesture is null)
        {
            _tapGesture = new TapGestureRecognizer();
            CardBorder.GestureRecognizers.Add(_tapGesture);
        }

        _tapGesture.Command = TapCommand;
        _tapGesture.CommandParameter = TapCommandParameter;
    }
}
