using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class LeaderboardPage : ContentPage
{
    private readonly LeaderboardViewModel _viewModel;

    public LeaderboardPage(LeaderboardViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }
}
