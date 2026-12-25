using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class RichContentLibraryPage : ContentPage, IQueryAttributable
{
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("tab", out var tab) && tab?.ToString() is { Length: > 0 } name)
        {
            _viewModel.SelectTabCommand.Execute(name);
        }
    }

    private readonly RichContentLibraryViewModel _viewModel;

    public RichContentLibraryPage(RichContentLibraryViewModel viewModel)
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
