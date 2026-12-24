using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class AiTutorPage : ContentPage
{
    private readonly AiTutorViewModel _viewModel;

    public AiTutorPage(AiTutorViewModel viewModel)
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
