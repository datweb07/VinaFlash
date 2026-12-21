using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class PlacementTestPage : ContentPage
{
    private readonly PlacementTestViewModel _vm;

    public PlacementTestPage(PlacementTestViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        BindingContext = _vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadCommand.ExecuteAsync(null);
    }
}
