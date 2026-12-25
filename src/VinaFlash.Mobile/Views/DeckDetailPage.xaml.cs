using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class DeckDetailPage : ContentPage
{
    private readonly DeckDetailViewModel _viewModel;

    public DeckDetailPage(DeckDetailViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => _viewModel.LoadCommand.ExecuteAsync(null));
    }
}
