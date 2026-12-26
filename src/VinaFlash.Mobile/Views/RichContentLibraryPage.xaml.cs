using VinaFlash.Mobile.Components;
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
        _viewModel.LineTold += () => Safely.Run(ShowLatestAsync);
    }

    /// <summary>Đợi câu mới xếp xong chỗ rồi mới biết cuộn tới đâu.</summary>
    private async Task ShowLatestAsync()
    {
        await Task.Delay(120);
        if (Reader.ContentSize.Height > Reader.Height) await Reader.ScrollToAsync(0, Reader.ContentSize.Height - Reader.Height, !Motion.Reduced);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => _viewModel.LoadAsync());
    }
}
