using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Kéo để làm mới với Flashy vỗ cánh thay cho vòng xoay của hệ thống. Cử chỉ kéo vẫn do hệ thống lo;
/// vòng xoay gốc bị ẩn. Nội dung trang lùi xuống nhường chỗ cho Flashy rồi trở lại khi xong, không gì bị che.
/// </summary>
[ContentProperty(nameof(Body))]
public sealed partial class VfRefreshView : Grid
{
    private const double Size = 56, Parked = 8, Gap = Size + 2 * Parked;

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(VfRefreshView));

    public static readonly BindableProperty IsRefreshingProperty = BindableProperty.Create(
        nameof(IsRefreshing), typeof(bool), typeof(VfRefreshView), false, propertyChanged: (b, _, _) => ((VfRefreshView)b).Update());

    private readonly RefreshView _inner = new() { RefreshColor = Colors.Transparent };
    private readonly ContentView _bird;
    private FlashyView? _flashy;
    private bool _shown;
    private bool _pulled;

    public VfRefreshView()
    {
        _bird = new ContentView
        {
            WidthRequest = Size,
            HeightRequest = Size,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            TranslationY = -Size,
            Opacity = 0,
            InputTransparent = true
        };
        IsClippedToBounds = true;
        Children.Add(_inner);
        Children.Add(_bird);
        _inner.Refreshing += OnPulled;
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
    }

    public View? Body
    {
        get => _inner.Content;
        set => _inner.Content = value;
    }

    /// <summary>Khung xương của trang, hiện trong lần tải đầu khi chưa có gì để xem.</summary>
    public PageShape? Bones { get; set; }

    private View? _bones;
    private bool _loadedOnce;

    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    /// <summary>Đang tải vì lý do khác ngoài kéo tay (mở trang, tải lại).</summary>
    public bool IsRefreshing { get => (bool)GetValue(IsRefreshingProperty); set => SetValue(IsRefreshingProperty, value); }

    partial void Attach();

    partial void Detach();

    private void OnPulled(object? sender, EventArgs e) => Safely.Run(() => OnPulledAsync(sender, e));

    private async Task OnPulledAsync(object? sender, EventArgs e)
    {
        _pulled = true;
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
        if (ShowBones(busy)) return;
        if (busy == _shown) return;
        _shown = busy;
        if (busy)
        {
            Follow(1);
            _ = Slide(1, MotionTokens.Standard);
            return;
        }

        _ = LeaveAsync();
    }

    private async Task LeaveAsync()
    {
        await Slide(0, MotionTokens.Standard);
        if (_shown) return;
        _pulled = false;
        if (_flashy is null) return;
        // Bỏ hẳn hoạt họa khi không dùng để không vẽ ngầm
        Motion.Stop(_flashy, "lottie");
        _bird.Content = _flashy = null;
    }

    private double _open;

    private Task Slide(double to, double milliseconds) => Motion.Value(this, "gap", _open, to, milliseconds, Open, Easing.CubicOut);

    /// <summary>Khoảng trống phía trên mở từ 0 tới 1; Flashy và nội dung đi cùng nhau.</summary>
    private void Open(double progress)
    {
        _open = progress;
        _bird.TranslationY = -Size - Parked + Gap * progress;
        _bird.Opacity = progress;
        // Kéo tay trên iPhone và Mac thì hệ thống đã tự chừa chỗ, dời thêm nữa là hở hai lần
        if (Body is { } body) body.TranslationY = _pulled && ThisDevice.IsApple ? 0 : Gap * progress;
    }

    /// <summary>Lần tải đầu của trang: khung xương thay cho Flashy, xong thì tan để lộ nội dung.</summary>
    private bool ShowBones(bool busy)
    {
        if (Bones is not { } shape || _loadedOnce) return false;
        if (busy)
        {
            if (_bones is null)
            {
                var cover = new Grid { Children = { PageBones.For(shape) } };
                cover.BackgroundColor = ThemeTokenHelper.Themed("Canvas");
                Children.Add(_bones = cover);
            }

            return true;
        }

        if (_bones is not { } done) return false;
        _loadedOnce = true;
        _bones = null;
        done.InputTransparent = true;
        _ = RevealAsync();
        return true;

        async Task RevealAsync()
        {
            await Motion.Fade(done, 0, MotionTokens.Exit);
            Children.Remove(done);
        }
    }

    /// <summary>Ngón tay đang kéo: Flashy ló dần ra theo, <paramref name="progress"/> từ 0 tới 1.</summary>
    private void Follow(double progress)
    {
        if (_flashy is null) _bird.Content = _flashy = new FlashyView(Size - 12, FlashyMood.Fly) { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        if (_shown) return;
        Open(progress);
    }
}
