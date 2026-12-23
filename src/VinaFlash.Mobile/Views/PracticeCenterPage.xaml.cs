using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class PracticeCenterPage : ContentPage
{
    private readonly PracticeCenterViewModel _viewModel;

    public PracticeCenterPage(PracticeCenterViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_viewModel.IsHubVisible)
        {
            await _viewModel.LoadOverviewAsync();
        }
    }
}
