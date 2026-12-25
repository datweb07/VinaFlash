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

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => _viewModel.LoadAsync());
    }
}
