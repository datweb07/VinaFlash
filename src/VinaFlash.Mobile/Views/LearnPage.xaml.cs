using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class LearnPage : ContentPage
{
    private readonly LearnViewModel _viewModel;

    public LearnPage(LearnViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }
}
