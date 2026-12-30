using System.Windows.Input;
using Microsoft.Maui.Controls.Shapes;

namespace VinaFlash.Mobile.Components;

/// <summary>Nút tự chấm sau khi lật thẻ: tên mức ở trên, bao lâu nữa gặp lại ở dưới.</summary>
public sealed class RateButton : ContentView, ITestName
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(nameof(Title), typeof(string), typeof(RateButton), string.Empty, propertyChanged: Refresh);
    public static readonly BindableProperty DetailProperty = BindableProperty.Create(nameof(Detail), typeof(string), typeof(RateButton), string.Empty, propertyChanged: Refresh);
    public static readonly BindableProperty ToneProperty = BindableProperty.Create(nameof(Tone), typeof(ComponentTone), typeof(RateButton), ComponentTone.Neutral, propertyChanged: Refresh);
    public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(RateButton));
    public static readonly BindableProperty CommandParameterProperty = BindableProperty.Create(nameof(CommandParameter), typeof(object), typeof(RateButton));

    private readonly Label _title = new() { FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontBody, HorizontalTextAlignment = TextAlignment.Center, MaxLines = 1 };
    private readonly Label _detail = new() { FontFamily = "NunitoBold", FontSize = DesignTokens.FontCaption, HorizontalTextAlignment = TextAlignment.Center, MaxLines = 1 };
    private readonly Border _face;
    private readonly TouchArea _touch;

    public RateButton()
    {
        _face = new Border
        {
            StrokeThickness = DesignTokens.SizeBorder,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard },
            Padding = new Thickness(DesignTokens.Space4, DesignTokens.Space12),
            MinimumHeightRequest = 60,
            Content = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { _title, _detail } }
        };
        _touch = new TouchArea { Face = _face, Command = new Command(() => { if (Command?.CanExecute(CommandParameter) == true) Command.Execute(CommandParameter); }) };
        Content = _touch;
        Paint();
        this.OnDesignThemeChanged(Paint, painted: true);
    }

    string? ITestName.TestName => Title;

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Detail { get => (string)GetValue(DetailProperty); set => SetValue(DetailProperty, value); }
    public ComponentTone Tone { get => (ComponentTone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }

    private static void Refresh(BindableObject b, object _, object __) => ((RateButton)b).Paint();

    private void Paint()
    {
        var (soft, _, border) = ThemeTokenHelper.GetTonePalette(Tone);
        _title.Text = Title;
        _detail.Text = Detail;
        _title.TextColor = ThemeTokenHelper.Themed("TextPrimary");
        _detail.TextColor = ThemeTokenHelper.Themed("TextSecondary");
        _face.BackgroundColor = soft;
        _face.Stroke = new SolidColorBrush(border);
        _touch.Description = $"{Title}, {Detail}";
    }
}
