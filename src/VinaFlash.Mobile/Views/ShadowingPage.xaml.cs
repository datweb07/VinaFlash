using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class ShadowingPage : ContentPage
{
    private readonly ShadowingViewModel _viewModel;

    public ShadowingPage(ShadowingViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
        WaveformView.Drawable = _viewModel.Waveform;
        _viewModel.RequestWaveformInvalidate += OnWaveformInvalidate;
    }

    private void OnWaveformInvalidate()
    {
        WaveformView.Invalidate();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.Cleanup();
    }
}
