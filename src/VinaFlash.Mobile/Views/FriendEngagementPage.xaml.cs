using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class FriendEngagementPage : ContentPage
{
    private readonly FriendEngagementViewModel _viewModel;

    public FriendEngagementPage(FriendEngagementViewModel viewModel)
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
