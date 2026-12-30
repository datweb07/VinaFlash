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
        this.OnDesignThemeChanged(ApplyThemeColors, painted: true);
    }

    private void ApplyThemeColors()
    {
        BackgroundColor = IsElevated
            ? ThemeTokenHelper.Themed("SurfaceElevated")
            : ThemeTokenHelper.Themed("Surface");
        Stroke = new SolidColorBrush(ThemeTokenHelper.Themed("Border"));
    }

    private Button? _touch;

    /// <summary>Có lệnh thì phủ nút trong suốt lên thẻ, để thẻ lún và rung như mọi nút khác.</summary>
    private void SyncTapGesture()
    {
        if (_touch is not null)
        {
            _touch.Command = TapCommand;
            _touch.CommandParameter = TapCommandParameter;
            return;
        }

        if (TapCommand is null || Content is not { } inner) return;
        // Nút phủ cả phần đệm của thẻ
        _touch = new Button
        {
            BackgroundColor = Colors.Transparent, BorderWidth = 0, Padding = 0, MinimumHeightRequest = 0,
            Margin = new Thickness(-Padding.Left, -Padding.Top, -Padding.Right, -Padding.Bottom),
            Command = TapCommand, CommandParameter = TapCommandParameter
        };
        SemanticProperties.SetDescription(_touch, SemanticProperties.GetDescription(this) ?? Spoken(inner));
        PressBehavior.Attach(_touch, this);
        Content = null;
        Content = new Grid { Children = { inner, _touch } };
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(Content) && _touch is null && TapCommand is not null) SyncTapGesture();
    }

    /// <summary>Nút phủ kín thẻ nên trình đọc màn hình cần nghe lại chữ trong thẻ.</summary>
    private static string Spoken(View view) => string.Join(", ", view.GetVisualTreeDescendants().OfType<Label>().Select(l => l.Text).Where(s => !string.IsNullOrWhiteSpace(s)));
}
