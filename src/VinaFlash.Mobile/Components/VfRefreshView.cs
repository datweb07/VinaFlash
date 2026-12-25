using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Kéo để làm mới với Flashy vỗ cánh thay cho vòng xoay của hệ thống. Cử chỉ kéo vẫn do hệ thống lo;
/// vòng xoay gốc bị ẩn và Flashy đi theo đúng vị trí của nó.
/// </summary>
[ContentProperty(nameof(Body))]
public sealed partial class VfRefreshView : Grid
{
    private const double Size = 56, Parked = 12;

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(VfRefreshView));

    public static readonly BindableProperty IsRefreshingProperty = BindableProperty.Create(
        nameof(IsRefreshing), typeof(bool), typeof(VfRefreshView), false, propertyChanged: (b, _, _) => ((VfRefreshView)b).Update());

    private readonly RefreshView _inner = new() { RefreshColor = Colors.Transparent };
    private readonly Border _bubble;
    private FlashyView? _flashy;
    private bool _shown;

    public VfRefreshView()
    {
        _bubble = new Border
        {
            WidthRequest = Size,
            HeightRequest = Size,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            TranslationY = -Size,
            Opacity = 0,
            InputTransparent = true,
            StrokeThickness = DesignTokens.SizeBorder,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusRound }
        };
        _bubble.SetAppThemeColor(BackgroundColorProperty, ThemeTokenHelper.Get("CanvasLight"), ThemeTokenHelper.Get("SurfaceElevatedDark"));
        _bubble.SetAppThemeColor(Border.StrokeProperty, ThemeTokenHelper.Get("BorderLight"), ThemeTokenHelper.Get("BorderDark"));
        IsClippedToBounds = true;
        Children.Add(_inner);
        Children.Add(_bubble);
        _inner.Refreshing += OnPulled;
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
    }

    public View? Body
    {
        get => _inner.Content;
        set => _inner.Content = value;
    }

    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    /// <summary>Đang tải vì lý do khác ngoài kéo tay (mở trang, tải lại).</summary>
    public bool IsRefreshing { get => (bool)GetValue(IsRefreshingProperty); set => SetValue(IsRefreshingProperty, value); }

    partial void Attach();

    partial void Detach();

    private void OnPulled(object? sender, EventArgs e) => Safely.Run(() => OnPulledAsync(sender, e));

    private async Task OnPulledAsync(object? sender, EventArgs e)
    {
        Update();
        try
        {
            if (Command is IAsyncRelayCommand slow) await slow.ExecuteAsync(null);
            else if (Command?.CanExecute(null) == true) Command.Execute(null);
        }
        catch (Exception ex)
        {
            // Trang tự báo lỗi của mình; ở đây chỉ cần cất Flashy đi
            System.Diagnostics.Debug.WriteLine(ex);
        }
        finally
        {
            _inner.IsRefreshing = false;
            Update();
        }
    }

    private void Update()
    {
        bool busy = IsRefreshing || _inner.IsRefreshing;
        if (busy == _shown) return;
        _shown = busy;
        if (busy)
        {
            Follow(1);
            _ = Motion.SlideTo(_bubble, _bubble.TranslationY, Parked, MotionTokens.Standard);
            _ = Motion.Fade(_bubble, 1);
            return;
        }

        _ = Motion.SlideTo(_bubble, _bubble.TranslationY, -Size, MotionTokens.Exit, Easing.CubicIn);
        _ = Motion.Fade(_bubble, 0, MotionTokens.Exit);
        if (_flashy is not null) Motion.Stop(_flashy, "lottie");
        // Bỏ hẳn hoạt họa khi không dùng để không vẽ ngầm
        _bubble.Content = _flashy = null;
    }

    /// <summary>Ngón tay đang kéo: Flashy ló dần ra theo, <paramref name="progress"/> từ 0 tới 1.</summary>
    private void Follow(double progress)
    {
        if (_flashy is null) _bubble.Content = _flashy = new FlashyView(Size - 12, FlashyMood.Fly) { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        if (_shown) return;
        _bubble.TranslationY = -Size + (Size + Parked) * progress;
        _bubble.Opacity = progress;
    }
}
