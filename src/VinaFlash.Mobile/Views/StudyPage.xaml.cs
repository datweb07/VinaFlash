using VinaFlash.Mobile.Components;
using VinaFlash.Application.Exercises;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;
using VinaFlash.Mobile.ViewModels;
using VinaFlash.Application.Effects;

namespace VinaFlash.Mobile.Views;

public partial class StudyPage : ContentPage, IKeyTarget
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

    /// <summary>Phím cách hoặc Enter lật thẻ; lật rồi thì 1 đến 4 là bốn nút chấm, từ trái sang.</summary>
    public bool OnKey(LessonKey key, bool typing)
    {
        if (typing || !_viewModel.HasActiveCard) return false;
        if (key is LessonKey.Space or LessonKey.Enter)
        {
            if (!_viewModel.IsFlipped) _viewModel.FlipCardCommand.Execute(null);
            return true;
        }

        ReviewRating? rating = key switch
        {
            LessonKey.One => ReviewRating.Again,
            LessonKey.Two => ReviewRating.Hard,
            LessonKey.Three => ReviewRating.Good,
            LessonKey.Four => ReviewRating.Easy,
            _ => null
        };
        if (rating is not { } chosen || !_viewModel.IsFlipped || !_viewModel.RateCardCommand.CanExecute(chosen)) return false;
        _viewModel.RateCardCommand.Execute(chosen);
        return true;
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
        _viewModel.RequestRatedAnimation += AnimateRatedAsync;
        await _viewModel.LoadSessionCommand.ExecuteAsync(null);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.RequestFlipAnimation -= AnimateFlipAsync;
        _viewModel.RequestNextCardAnimation -= AnimateNextCardAsync;
        _viewModel.RequestRatedAnimation -= AnimateRatedAsync;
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

    private readonly RecallLadder _ladder = new();
    private bool _thrown;

    /// <summary>Nhớ: thẻ xanh lên, sáng lướt qua rồi rơi khỏi chồng. Quên: thẻ ngả màu cam, nghiêng rồi tuột về cuối chồng.</summary>
    private async Task AnimateRatedAsync(ReviewRating rating)
    {
        bool remembered = rating != ReviewRating.Again;
        _sound.Play(_ladder.Next(remembered));
        if (_thrown)
        {
            // Thẻ vừa được ném đi bằng tay
            _thrown = false;
            return;
        }

        var card = FlashcardContainer;
        var (soft, _, border) = ThemeTokenHelper.GetTonePalette(remembered ? ComponentTone.Success : ComponentTone.Warning);
        card.BackgroundColor = soft;
        card.Stroke = new SolidColorBrush(border);
        double fall = Deck.Height;
        if (!remembered)
        {
            await Motion.RunAsync(card, "rate", 560, t =>
            {
                card.Rotation = Motion.Keys(t, (0, 0), (0.18, -2.5), (0.36, 1.5), (0.5, 0), (1, 13));
                card.TranslationY = Motion.Keys(t, (0.5, 0), (1, fall * 0.8));
                card.Opacity = Motion.Keys(t, (0.7, 1), (1, 0));
            }, Easing.Linear);
            return;
        }

        _ = Gloss.SweepAsync(380);
        _ = Twinkle.PlayAsync(Deck, new Twinkle.Spot(0.03, 0.02, 26, 60), new Twinkle.Spot(0.97, 0.9, 20, 160));
        await Motion.RunAsync(card, "rate", 520, t =>
        {
            card.Scale = Motion.Keys(t, (0, 1), (0.14, 0.985), (0.4, 1.02), (0.62, 1.02), (1, 0.98));
            card.TranslationY = Motion.Keys(t, (0, 0), (0.14, 3), (0.4, -10), (0.62, -10), (1, fall));
            card.Opacity = Motion.Keys(t, (0.8, 1), (1, 0));
        }, Easing.Linear);
    }

    /// <summary>Thẻ kế tiếp nhô lên từ chồng thẻ.</summary>
    private async Task AnimateNextCardAsync()
    {
        _sound.Play(SoundEffect.CardThrow);
        SettleCard();
        ShowStack();
        var card = FlashcardContainer;
        await Motion.RunAsync(card, "next", MotionTokens.Standard, t =>
        {
            card.Scale = 0.94 + 0.06 * t;
            card.TranslationY = 16 * (1 - t);
            card.Opacity = Math.Min(1, 0.4 + t);
        });
    }

    /// <summary>Đưa thẻ về dáng ban đầu, trả lại màu của kiểu chung.</summary>
    private void SettleCard()
    {
        var card = FlashcardContainer;
        (card.TranslationX, card.TranslationY, card.Rotation, card.Scale, card.Opacity) = (0, 0, 0, 1, 1);
        card.ClearValue(BackgroundColorProperty);
        card.ClearValue(Border.StrokeProperty);
    }

    private void ShowStack()
    {
        int behind = _viewModel.HasActiveCard ? _viewModel.RemainingCount - 1 : 0;
        (Stack1.Opacity, Stack2.Opacity, Stack3.Opacity) = (behind > 0 ? 1 : 0, behind > 1 ? 1 : 0, behind > 2 ? 1 : 0);
    }

    /// <summary>Hết hàng đợi: một tiếng kết phiên thay cho tiếng lướt thẻ.</summary>
    private void WatchForFinish(StudyViewModel viewModel) => viewModel.PropertyChanged += (_, e) =>
    {
        if (e.PropertyName is nameof(StudyViewModel.HasActiveCard) or nameof(StudyViewModel.RemainingCount)) ShowStack();
        if (e.PropertyName != nameof(StudyViewModel.IsCompleted) || !viewModel.IsCompleted) return;
        SettleCard();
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
        _thrown = true;
        await _viewModel.RateCardCommand.ExecuteAsync(rating);
        _thrown = false;
        FlashcardContainer.Opacity = 1;
    }

    private Task SpringBackAsync() =>
        Motion.Value(FlashcardContainer, "drag", _dragX, 0, MotionTokens.Standard, Drag, Motion.Overshoot);
}
