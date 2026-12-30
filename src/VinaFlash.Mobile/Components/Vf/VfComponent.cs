using VinaFlash.Mobile.Resources.Strings;
using System.Windows.Input;
using Microsoft.Maui.Controls.Shapes;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Nền chung của các component mới: bốn trạng thái (thường, đang nhấn, vô hiệu, đang tải),
/// tự vẽ lại khi đổi sáng/tối hoặc độ tương phản, tôn trọng "Giảm chuyển động".
/// </summary>
public abstract class VfComponent : ContentView
{
    public static readonly BindableProperty IsLoadingProperty = BindableProperty.Create(
        nameof(IsLoading), typeof(bool), typeof(VfComponent), false, propertyChanged: OnVisualChanged);

    private bool _pendingRender = true;

    protected VfComponent()
    {
        this.OnDesignThemeChanged(Render);
    }

    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    protected static BindableProperty Prop<TOwner, TValue>(string name, TValue? defaultValue = default) =>
        BindableProperty.Create(name, typeof(TValue), typeof(TOwner), defaultValue, propertyChanged: OnVisualChanged);

    protected static void OnVisualChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((VfComponent)bindable).Invalidate();

    /// <summary>Gom nhiều lần đổi thuộc tính (lúc nạp XAML) thành một lần vẽ.</summary>
    protected void Invalidate()
    {
        if (_pendingRender) return;
        _pendingRender = true;
        Dispatcher.Dispatch(Render);
    }

    protected override void OnParentSet()
    {
        base.OnParentSet();
        if (Parent is not null) Render();
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(IsEnabled)) Invalidate();
    }

    private void Render()
    {
        _pendingRender = false;
        var view = IsLoading ? BuildSkeleton() : Build();
        view.Opacity = IsEnabled ? 1 : 0.45;
        if (IsLoading) SemanticProperties.SetDescription(view, AppStrings.Loading);
        Content = view;
    }

    protected abstract View Build();

    /// <summary>Khung xương đúng hình dạng component.</summary>
    protected virtual View BuildSkeleton() => Block(-1, 56, 16);

    protected static Border Block(double width, double height, double radius) => new()
    {
        WidthRequest = width,
        HeightRequest = height,
        StrokeThickness = 0,
        StrokeShape = new RoundRectangle { CornerRadius = radius },
        BackgroundColor = ThemeTokenHelper.Themed("Skeleton")
    };

    protected static Label Text(string? text, string style, Color? color = null)
    {
        var label = new Label { Text = text, VerticalOptions = LayoutOptions.Center };
        if (Microsoft.Maui.Controls.Application.Current?.Resources.TryGetValue(style, out var value) == true)
        {
            label.Style = (Style)value;
        }

        label.TextColor = color ?? ThemeTokenHelper.Themed(style is "VfLabel" or "VfCaption" ? "TextSecondary" : "TextPrimary");
        return label;
    }

    protected static Image Icon(string source, double size) => new()
    {
        Source = source,
        WidthRequest = size,
        HeightRequest = size,
        Aspect = Aspect.AspectFit,
        HorizontalOptions = LayoutOptions.Center,
        VerticalOptions = LayoutOptions.Center,
        InputTransparent = true
    };

    protected static Border Box(View content, Color background, Color stroke, double radius, double thickness = 2) => new()
    {
        Content = content,
        BackgroundColor = background,
        Stroke = stroke,
        StrokeThickness = thickness,
        StrokeShape = new RoundRectangle { CornerRadius = radius }
    };

    /// <summary>Số báo trên nền đỏ; trên 99 hiện "99+".</summary>
    protected static Border Badge(int count)
    {
        var label = Text(count > 99 ? "99+" : count.ToString(), "VfCaption", ThemeTokenHelper.Get("OnColor"));
        label.FontSize = DesignTokens.FontCaption;
        label.FontFamily = "NunitoExtraBold";
        label.HorizontalOptions = LayoutOptions.Center;
        var badge = Box(label, ThemeTokenHelper.Get("ButtonDangerFace"), Colors.Transparent, 999, 0);
        badge.MinimumWidthRequest = 22;
        badge.Padding = new Thickness(6, 1);
        badge.VerticalOptions = LayoutOptions.Center;
        badge.InputTransparent = true;
        return badge;
    }

    /// <summary>
    /// Phủ một nút trong suốt lên nội dung: có sự kiện nhấn/thả đáng tin trên mọi nền tảng
    /// và trình đọc màn hình nhận ra đây là nút.
    /// </summary>
    protected View Tappable(View content, string description, Action onTap, bool enabled = true, string? id = null) =>
        Touchable(content, description, onTap, enabled && IsEnabled, id);

    /// <summary>Bản dùng ngoài component: mọi vùng chạm trong app đi qua đây nên đều lún, rung và đọc được như một nút.</summary>
    public static View Touchable(View content, string description, Func<Task> onTap, bool enabled = true) =>
        Touchable(content, description, () => Services.Safely.Run(onTap), enabled);

    /// <param name="id">Mã cho kiểm thử khi lời mô tả có ghép dữ liệu; bỏ trống thì <see cref="TestId"/> tự đặt.</param>
    public static View Touchable(View content, string description, Action onTap, bool enabled = true, string? id = null)
    {
        var overlay = new Button
        {
            BackgroundColor = Colors.Transparent,
            BorderWidth = 0,
            Padding = 0,
            MinimumHeightRequest = 0,
            MinimumWidthRequest = 0,
            IsEnabled = enabled
        };
        if (id is not null) overlay.AutomationId = id;
        SemanticProperties.SetDescription(overlay, description);

        PressBehavior.Attach(overlay, content);
        overlay.Clicked += (_, _) => onTap();

        var grid = new Grid();
        grid.Add(content);
        grid.Add(overlay);
        return grid;
    }

    protected static void Execute(ICommand? command, object? parameter = null)
    {
        if (command?.CanExecute(parameter) == true) command.Execute(parameter);
    }
}
