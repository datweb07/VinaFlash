using EnglishFlash.Mobile.ViewModels;

namespace EnglishFlash.Mobile.Views;

public partial class CardEditorPage : ContentPage
{
    private readonly CardEditorViewModel _viewModel;

    public CardEditorPage(CardEditorViewModel viewModel)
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
