using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class CardEditorPage : ContentPage
{
    private readonly CardEditorViewModel _viewModel;

    public CardEditorPage(CardEditorViewModel viewModel)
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
