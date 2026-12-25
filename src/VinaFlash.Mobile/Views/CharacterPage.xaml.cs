using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class CharacterPage : ContentPage
{
    private readonly CharacterViewModel _viewModel;

    public CharacterPage(CharacterViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
        AvatarPreviewCanvas.Drawable = _viewModel.PreviewDrawable;
        _viewModel.RequestPreviewInvalidate += () => AvatarPreviewCanvas.Invalidate();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(() => _viewModel.LoadAsync());
    }
}
