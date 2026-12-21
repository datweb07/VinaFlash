using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// SurfaceCard chuẩn VinaFlash Design System (viền 2dp, bo góc 16dp, hỗ trợ Default & Elevated).
/// Kế thừa trực tiếp từ Border để giữ nguyên BindingContext kế thừa.
/// </summary>
public class SurfaceCard : Border
{
    public static readonly BindableProperty CardPaddingProperty = BindableProperty.Create(
        nameof(CardPadding), typeof(Thickness), typeof(SurfaceCard), new Thickness(16),
        propertyChanged: (b, _, newValue) =>
        {
            if (b is SurfaceCard card && newValue is Thickness t)
            {
                card.Padding = t;
            }
        });

    public static readonly BindableProperty IsElevatedProperty = BindableProperty.Create(
        nameof(IsElevated), typeof(bool), typeof(SurfaceCard), false,
        propertyChanged: (b, _, _) => ((SurfaceCard)b).ApplyThemeColors());

    public static readonly BindableProperty TapCommandProperty = BindableProperty.Create(
        nameof(TapCommand), typeof(ICommand), typeof(SurfaceCard),
        propertyChanged: (b, _, _) => ((SurfaceCard)b).SyncTapGesture());

    public static readonly BindableProperty TapCommandParameterProperty = BindableProperty.Create(
        nameof(TapCommandParameter), typeof(object), typeof(SurfaceCard),
        propertyChanged: (b, _, _) => ((SurfaceCard)b).SyncTapGesture());

    private TapGestureRecognizer? _tapGesture;

    public Thickness CardPadding
    {
        get => (Thickness)GetValue(CardPaddingProperty);
        set => SetValue(CardPaddingProperty, value);
    }

    public bool IsElevated
    {
        get => (bool)GetValue(IsElevatedProperty);
        set => SetValue(IsElevatedProperty, value);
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
        StrokeThickness = 2;
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(16) };
        Padding = new Thickness(16);

        ApplyThemeColors();
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += (_, _) => ApplyThemeColors();
        }
    }

    private void ApplyThemeColors()
    {
        BackgroundColor = IsElevated
            ? ThemeTokenHelper.GetColor("SurfaceElevatedLight", "SurfaceElevatedDark", Color.FromArgb("#F7F7F7"))
            : ThemeTokenHelper.GetColor("SurfaceLight", "SurfaceDark", Colors.White);
        Stroke = new SolidColorBrush(ThemeTokenHelper.GetColor("BorderLight", "BorderDark", Color.FromArgb("#E5E5E5")));
    }

    private void SyncTapGesture()
    {
        if (TapCommand is null)
        {
            if (_tapGesture is not null)
            {
                GestureRecognizers.Remove(_tapGesture);
                _tapGesture = null;
            }
            return;
        }

        if (_tapGesture is null)
        {
            _tapGesture = new TapGestureRecognizer();
            GestureRecognizers.Add(_tapGesture);
        }

        _tapGesture.Command = TapCommand;
        _tapGesture.CommandParameter = TapCommandParameter;
    }
}
