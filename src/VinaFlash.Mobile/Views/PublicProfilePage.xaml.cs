using VinaFlash.Application.Avatar;
using VinaFlash.Mobile.Components.Avatar;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class PublicProfilePage : ContentPage
{
    private readonly PublicProfileViewModel _viewModel;
    private readonly AvatarCanvasDrawable _avatarDrawable = new();

    public PublicProfilePage(PublicProfileViewModel viewModel)
    {
        InitializeComponent();
        GiftRow.Command = Safely.Command(async () => await Shell.Current.GoToAsync("friend-engagement"));
        _viewModel = viewModel;
        BindingContext = _viewModel;

        PublicAvatarCanvas.Drawable = _avatarDrawable;
        _viewModel.AvatarUpdated += OnAvatarUpdated;
    }

    private void OnAvatarUpdated(object? sender, AvatarConfigDto config)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _avatarDrawable.Config = config;
            PublicAvatarCanvas.Invalidate();
        });
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.AvatarUpdated -= OnAvatarUpdated;
    }
}
