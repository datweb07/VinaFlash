using VinaFlash.Mobile.Components;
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
        _viewModel.Updated += ShowLatest;
    }

    /// <summary>Tin mới nằm dưới cùng; đợi bố cục xong mới biết cuộn tới đâu.</summary>
    private void ShowLatest() => Safely.Run(() => ShowLatestAsync());

    private async Task ShowLatestAsync()
    {
        await Task.Delay(120);
        if (Chat.Content is null || Chat.ContentSize.Height <= Chat.Height) return;
        await Chat.ScrollToAsync(0, Chat.ContentSize.Height - Chat.Height, !Motion.Reduced);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => _viewModel.LoadAsync());
    }
}
