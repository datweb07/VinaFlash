using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Card tối giản chuẩn Material 3 (phẳng, viền 1dp, bo góc 12) kế thừa trực tiếp từ Border
/// để giữ nguyên BindingContext kế thừa và đảm bảo render ổn định trên cả Android & Windows.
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
        StrokeThickness = 1;
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(12) };
        Padding = new Thickness(16);

        ApplyThemeColors();
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += (_, _) => ApplyThemeColors();
        }
    }

    private void ApplyThemeColors()
    {
        BackgroundColor = ThemeTokenHelper.GetColor("SurfaceLight", "SurfaceDark", Color.FromArgb("#F8F9FA"));
        Stroke = new SolidColorBrush(ThemeTokenHelper.GetColor("BorderLight", "BorderDark", Color.FromArgb("#DADCE0")));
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
