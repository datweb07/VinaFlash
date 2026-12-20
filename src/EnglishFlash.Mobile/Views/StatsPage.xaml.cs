using EnglishFlash.Mobile.ViewModels;

namespace EnglishFlash.Mobile.Views;

public partial class StatsPage : ContentPage
{
    private readonly StatsViewModel _viewModel;

    public StatsPage(StatsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.ChartDataUpdated += OnChartDataUpdated;
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += OnThemeChanged;
        }

        await _viewModel.LoadStatsCommand.ExecuteAsync(null);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.ChartDataUpdated -= OnChartDataUpdated;
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged -= OnThemeChanged;
        }
    }

    private void OnChartDataUpdated() => WeeklyChartView.Invalidate();

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => _viewModel.RefreshTheme();
}
