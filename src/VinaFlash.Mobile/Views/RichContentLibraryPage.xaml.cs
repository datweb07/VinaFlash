using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class RichContentLibraryPage : ContentPage
{
    private readonly RichContentLibraryViewModel _viewModel;

    public RichContentLibraryPage(RichContentLibraryViewModel viewModel)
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
