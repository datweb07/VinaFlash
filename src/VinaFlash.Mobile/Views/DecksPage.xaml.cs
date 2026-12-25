using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class DecksPage : ContentPage
{
    private readonly DecksViewModel _viewModel;

    public DecksPage(DecksViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => _viewModel.LoadDecksCommand.ExecuteAsync(null));
    }
}
