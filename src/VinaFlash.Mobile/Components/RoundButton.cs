using System.Windows.Input;
using VinaFlash.Application.Interfaces;
using Microsoft.Maui.Controls.Shapes;

namespace VinaFlash.Mobile.Components;

/// <summary>Nút tròn nổi có hình ở giữa: loa, nghe chậm, micro. Nhấn thì lún xuống như mọi nút khác.</summary>
public sealed class RoundButton : ContentView
{
    public static readonly BindableProperty IconProperty = BindableProperty.Create(nameof(Icon), typeof(string), typeof(RoundButton), string.Empty, propertyChanged: Refresh);
    public static readonly BindableProperty DescriptionProperty = BindableProperty.Create(nameof(Description), typeof(string), typeof(RoundButton), string.Empty, propertyChanged: Refresh);
    public static readonly BindableProperty SizeProperty = BindableProperty.Create(nameof(Size), typeof(double), typeof(RoundButton), 56d, propertyChanged: Refresh);
    public static readonly BindableProperty ToneProperty = BindableProperty.Create(nameof(Tone), typeof(ComponentTone), typeof(RoundButton), ComponentTone.Accent, propertyChanged: Refresh);
    public static readonly BindableProperty IsQuietProperty = BindableProperty.Create(nameof(IsQuiet), typeof(bool), typeof(RoundButton), false, propertyChanged: Refresh);
    public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(RoundButton));

    /// <summary>Câu mà nút này đọc: lúc máy đang đọc đúng câu đó, vòng sóng tỏa ra quanh nút.</summary>
    public static readonly BindableProperty SpokenTextProperty = BindableProperty.Create(nameof(SpokenText), typeof(string), typeof(RoundButton), string.Empty);

    private readonly Border _wave = new() { StrokeThickness = 3, InputTransparent = true, VerticalOptions = LayoutOptions.Start, BackgroundColor = Colors.Transparent, Opacity = 0 };
    private readonly Border _shadow = new() { StrokeThickness = 0, InputTransparent = true, VerticalOptions = LayoutOptions.End };
    private readonly Border _face = new() { StrokeThickness = DesignTokens.SizeBorder, VerticalOptions = LayoutOptions.Start };
    private readonly Image _icon = new() { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
    private readonly Button _touch = new() { BackgroundColor = Colors.Transparent, BorderWidth = 0, Padding = 0 };

    public RoundButton()
    {
        HorizontalOptions = VerticalOptions = LayoutOptions.Center;
        _face.Content = _icon;
        _touch.Clicked += (_, _) =>
        {
            _ = Motion.Pulse(_icon, 1.12);
            if (Command?.CanExecute(null) == true) Command.Execute(null);
        };
        PressBehavior.Attach(_touch, _face, shadow: _shadow);
        Content = new Grid { Children = { _wave, _shadow, _face, _touch } };
        this.OnSpeech(Wave);
        Paint();
        this.OnDesignThemeChanged(Paint, painted: true);
    }

    public string Icon { get => (string)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public ComponentTone Tone { get => (ComponentTone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }

    /// <summary>Nền nhạt có viền, dành cho nút phụ đứng cạnh nút chính.</summary>
    public bool IsQuiet { get => (bool)GetValue(IsQuietProperty); set => SetValue(IsQuietProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public string? SpokenText { get => (string?)GetValue(SpokenTextProperty); set => SetValue(SpokenTextProperty, value); }

    private void Wave(SpokenPart? part)
    {
        bool mine = part is not null && part.Text == SpokenText?.Trim() && part.Slow == (Icon == VfIcons.SpeakerSlow);
        if (!mine)
        {
            Motion.Stop(_wave, "wave");
            return;
        }

        if (Motion.IsRunning(_wave, "wave")) return;
        Motion.Loop(_wave, "wave", part!.Slow ? 1300 : 900, t =>
        {
            _wave.Scale = 1 + 0.38 * Easing.CubicOut.Ease(t);
            _wave.Opacity = 0.75 * (1 - t);
        }, rest: 1, laps: 0);
    }

    private static void Refresh(BindableObject b, object _, object __) => ((RoundButton)b).Paint();

    private void Paint()
    {
        var (soft, _, border) = ThemeTokenHelper.GetTonePalette(Tone);
        var (fill, shadow, _) = ThemeTokenHelper.GetFilledButtonPalette(Tone);
        WidthRequest = Size;
        HeightRequest = Size + DesignTokens.SizePressDepth;
        foreach (var disc in new[] { _wave, _shadow, _face })
        {
            disc.WidthRequest = disc.HeightRequest = Size;
            disc.StrokeShape = new RoundRectangle { CornerRadius = Size / 2 };
        }

        _shadow.BackgroundColor = IsQuiet ? border : shadow;
        _wave.Stroke = new SolidColorBrush(border);
        _face.BackgroundColor = IsQuiet ? soft : fill;
        _face.Stroke = new SolidColorBrush(IsQuiet ? border : fill);
        _icon.WidthRequest = _icon.HeightRequest = Size * 0.52;
        if (Icon.Length > 0) _icon.Source = Icon;
        SemanticProperties.SetDescription(_touch, Description);
    }
}
