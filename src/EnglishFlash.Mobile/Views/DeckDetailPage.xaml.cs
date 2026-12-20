using EnglishFlash.Mobile.ViewModels;

namespace EnglishFlash.Mobile.Views;

public partial class DeckDetailPage : ContentPage
{
    private readonly DeckDetailViewModel _viewModel;

    public DeckDetailPage(DeckDetailViewModel viewModel)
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
