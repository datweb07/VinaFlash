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
    private readonly ISoundEffectService _sound;
    private bool _isAnimating;

    public StudyPage(StudyViewModel viewModel, IHapticFeedbackService haptic, ISoundEffectService sound)
    {
        InitializeComponent();
        _haptic = haptic;
        _sound = sound;
        WatchForFinish(viewModel);
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(AppearAsync);
    }

    private async Task AppearAsync()
    {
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
            _sound.Play(SoundEffect.CardFlip);
            await Motion.Flip(FlashcardContainer, () => _viewModel.IsFlipped = !_viewModel.IsFlipped);
        }
        finally
        {
            _isAnimating = false;
        }
    }

    private Task AnimateNextCardAsync()
    {
        _sound.Play(SoundEffect.CardThrow);
        return Motion.SlideIn(FlashcardContainer);
    }

    /// <summary>Hết hàng đợi: một tiếng kết phiên thay cho tiếng lướt thẻ.</summary>
    private void WatchForFinish(StudyViewModel viewModel) => viewModel.PropertyChanged += (_, e) =>
    {
        if (e.PropertyName != nameof(StudyViewModel.IsCompleted) || !viewModel.IsCompleted) return;
        _sound.Play(SoundEffect.AllDone);
        _haptic.Play(HapticEffect.Success);
    };

    private double _dragX;
    private CardVerdict _verdict;

    /// <summary>Kéo thẻ: đi theo ngón tay và nghiêng; qua ngưỡng thì thả tay là trả lời, chưa tới thì nảy về.</summary>
    private void OnCardPanned(object? sender, PanUpdatedEventArgs e) => Safely.Run(() => OnCardPannedAsync(sender, e));

    private async Task OnCardPannedAsync(object? sender, PanUpdatedEventArgs e)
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
