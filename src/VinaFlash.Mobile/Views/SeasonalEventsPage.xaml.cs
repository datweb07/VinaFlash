using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class SeasonalEventsPage : ContentPage
{
    private readonly SeasonalEventsViewModel _viewModel;

    public SeasonalEventsPage(SeasonalEventsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
