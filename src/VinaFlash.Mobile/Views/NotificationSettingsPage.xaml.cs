using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class NotificationSettingsPage : ContentPage
{
    private readonly NotificationSettingsViewModel _viewModel;

    public NotificationSettingsPage(NotificationSettingsViewModel viewModel)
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
