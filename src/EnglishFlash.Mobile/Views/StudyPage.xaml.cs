using EnglishFlash.Domain.Enums;
using EnglishFlash.Mobile.ViewModels;

namespace EnglishFlash.Mobile.Views;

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

            // Nửa đầu animation: xoay 0 -> 90 độ theo trục Y
            await FlashcardContainer.RotateYToAsync(90, 140, Easing.CubicIn);

            // Đổi nội dung mặt trước <-> mặt sau khi thẻ đang vuông góc màn hình
            _viewModel.IsFlipped = !_viewModel.IsFlipped;
            FlashcardContainer.RotationY = -90;

            // Nửa sau animation: xoay -90 -> 0 độ tạo hiệu ứng lật 3D mượt
            await FlashcardContainer.RotateYToAsync(0, 140, Easing.CubicOut);
        }
        finally
        {
            FlashcardContainer.RotationY = 0;
            _isAnimating = false;
        }
    }

    private async Task AnimateNextCardAsync()
    {
        FlashcardContainer.Opacity = 0;
        FlashcardContainer.TranslationX = 40;
        await Task.WhenAll(
            FlashcardContainer.FadeToAsync(1, 180, Easing.CubicOut),
            FlashcardContainer.TranslateToAsync(0, 0, 180, Easing.CubicOut));
    }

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
