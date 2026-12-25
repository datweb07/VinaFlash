using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class PrivacyCompliancePage : ContentPage
{
    private readonly PrivacyComplianceViewModel _viewModel;

    public PrivacyCompliancePage(PrivacyComplianceViewModel viewModel)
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
