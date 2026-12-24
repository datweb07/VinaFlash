using VinaFlash.Mobile.Components;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class StudyPage : ContentPage
{
    private readonly StudyViewModel _viewModel;
    private bool _isAnimating;

    public StudyPage(StudyViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.RequestFlipAnimation += AnimateFlipAsync;
        _viewModel.RequestNextCardAnimation += AnimateNextCardAsync;
        await _viewModel.LoadSessionCommand.ExecuteAsync(null);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.RequestFlipAnimation -= AnimateFlipAsync;
        _viewModel.RequestNextCardAnimation -= AnimateNextCardAsync;
        _viewModel.StopAudio();
    }

    private async Task AnimateFlipAsync()
    {
        if (_isAnimating)
        {
            return;
        }

        try
        {
            _isAnimating = true;

            await Motion.Flip(FlashcardContainer, () => _viewModel.IsFlipped = !_viewModel.IsFlipped);
        }
        finally
        {
            _isAnimating = false;
        }
    }

    private Task AnimateNextCardAsync() => Motion.SlideIn(FlashcardContainer);

    private async void OnCardSwipedLeft(object? sender, SwipedEventArgs e)
    {
        if (_viewModel.IsFlipped && !_viewModel.IsBusy)
        {
            await _viewModel.RateCardCommand.ExecuteAsync(ReviewRating.Again);
        }
    }

    private async void OnCardSwipedRight(object? sender, SwipedEventArgs e)
    {
        if (_viewModel.IsFlipped && !_viewModel.IsBusy)
        {
            await _viewModel.RateCardCommand.ExecuteAsync(ReviewRating.Good);
        }
    }
}
