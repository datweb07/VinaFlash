namespace VinaFlash.Mobile.Components;

/// <summary>
/// Khối skeleton placeholder nhẹ nhàng thay cho spinner đơn điệu khi đang tải dữ liệu.
/// </summary>
public partial class SkeletonBox : ContentView
{
    public static readonly BindableProperty BoxHeightProperty = BindableProperty.Create(
        nameof(BoxHeight), typeof(double), typeof(SkeletonBox), 72.0);

    public double BoxHeight
    {
        get => (double)GetValue(BoxHeightProperty);
        set => SetValue(BoxHeightProperty, value);
    }

    public SkeletonBox()
    {
        InitializeComponent();
    }
}
