using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class StatsPage : ContentPage
{
    private readonly StatsViewModel _viewModel;

    public StatsPage(StatsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
        this.OnDesignThemeChanged(_viewModel.RefreshTheme);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(AppearAsync);
    }

    private async Task AppearAsync()
    {
        _viewModel.ChartDataUpdated += OnChartDataUpdated;
        await _viewModel.LoadStatsCommand.ExecuteAsync(null);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.ChartDataUpdated -= OnChartDataUpdated;
    }

    private void OnChartDataUpdated() => WeeklyChartView.Invalidate();
}
