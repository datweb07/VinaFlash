using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class LearnPage : ContentPage
{
    private readonly LearnViewModel _viewModel;
    private CancellationTokenSource? _pulseCts;

    public LearnPage(LearnViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _pulseCts?.Cancel();
        _pulseCts = new CancellationTokenSource();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _pulseCts?.Cancel();
    }

    /// <summary>
    /// Hiệu ứng zoom nhẹ nhịp thở (chưa nhấn) cho nút bài học hiện tại.
    /// </summary>
    private async void OnLessonNodeLoaded(object? sender, EventArgs e)
    {
        if (sender is not VisualElement element) return;
        if (element.BindingContext is not LessonNodeViewModel { IsCurrent: true }) return;

        var token = _pulseCts?.Token ?? CancellationToken.None;
        try
        {
            while (!token.IsCancellationRequested && element.IsLoaded)
            {
                await element.ScaleToAsync(1.06, 750, Easing.SinInOut);
                if (token.IsCancellationRequested) break;
                await element.ScaleToAsync(0.96, 750, Easing.SinInOut);
            }
        }
        catch
        {
            // Bỏ qua khi trang đã đóng
        }
        finally
        {
            element.Scale = 1.0;
        }
    }

    /// <summary>
    /// Hiệu ứng zoom thu nhỏ khi nhấn rồi bật nảy đàn hồi khi nhả trước khi mở BottomSheet.
    /// </summary>
    private async void OnLessonNodeTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not VisualElement element) return;
        if (element.BindingContext is not LessonNodeViewModel node) return;

        try
        {
            await element.ScaleToAsync(0.86, 85, Easing.CubicOut);
            await element.ScaleToAsync(1.08, 110, Easing.CubicOut);
            await element.ScaleToAsync(1.0, 90, Easing.CubicInOut);
        }
        catch
        {
            element.Scale = 1.0;
        }

        _viewModel.OpenLessonCommand.Execute(node);
    }
}
