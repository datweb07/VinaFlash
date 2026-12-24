using VinaFlash.Mobile.Components;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Services.Rewards;
using VinaFlash.Mobile.ViewModels;
using VinaFlash.Application.Effects;

namespace VinaFlash.Mobile.Views;

public partial class StudyPage : ContentPage
{
    private readonly StudyViewModel _viewModel;
    private readonly IHapticFeedbackService _haptic;
    private bool _isAnimating;

    public StudyPage(StudyViewModel viewModel, IHapticFeedbackService haptic)
    {
        InitializeComponent();
        _haptic = haptic;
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

    private double _dragX;
    private CardVerdict _verdict;

    /// <summary>Kéo thẻ: đi theo ngón tay và nghiêng; qua ngưỡng thì thả tay là trả lời, chưa tới thì nảy về.</summary>
    private async void OnCardPanned(object? sender, PanUpdatedEventArgs e)
    {
        if (!_viewModel.IsFlipped || _viewModel.IsBusy || _isAnimating) return;
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                Motion.Stop(FlashcardContainer, "drag", settle: false);
                _dragX = 0;
                _verdict = CardVerdict.None;
                break;
            case GestureStatus.Running:
                Drag(e.TotalX);
                var verdict = CardDrag.Verdict(e.TotalX, FlashcardContainer.Width);
                if (verdict != _verdict && verdict != CardVerdict.None) _haptic.Play(HapticEffect.Select);
                _verdict = verdict;
                break;
            case GestureStatus.Completed:
                await DropCardAsync();
                break;
            case GestureStatus.Canceled:
                await SpringBackAsync();
                break;
        }
    }

    private void Drag(double dx)
    {
        double width = FlashcardContainer.Width;
        _dragX = dx;
        FlashcardContainer.TranslationX = dx;
        FlashcardContainer.Rotation = CardDrag.Angle(dx, width);
        double strength = CardDrag.Strength(dx, width);
        RememberedStamp.Opacity = dx > 0 ? strength : 0;
        ForgotStamp.Opacity = dx < 0 ? strength : 0;
    }

    private async Task DropCardAsync()
    {
        if (_verdict == CardVerdict.None)
        {
            await SpringBackAsync();
            return;
        }

        var rating = _verdict == CardVerdict.Remembered ? ReviewRating.Good : ReviewRating.Again;
        double from = _dragX, to = Math.Sign(from) * FlashcardContainer.Width * 1.4;
        _isAnimating = true;
        try
        {
            await Motion.RunAsync(FlashcardContainer, "drag", MotionTokens.Quick, t =>
            {
                FlashcardContainer.TranslationX = from + (to - from) * t;
                FlashcardContainer.Opacity = 1 - t;
            }, Easing.CubicIn);
        }
        finally
        {
            _isAnimating = false;
        }

        // Thẻ kế tiếp trượt vào từ RequestNextCardAnimation; lưu hỏng thì chính thẻ này quay lại
        Drag(0);
        await _viewModel.RateCardCommand.ExecuteAsync(rating);
        FlashcardContainer.Opacity = 1;
    }

    private Task SpringBackAsync() =>
        Motion.Value(FlashcardContainer, "drag", _dragX, 0, MotionTokens.Standard, Drag, Motion.Overshoot);
}
