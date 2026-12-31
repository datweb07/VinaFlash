using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public partial class StudyViewModel : BaseViewModel, IQueryAttributable
{
    private const string AutoSpeakPreferenceKey = "auto_speak_on_flip";

    private readonly IDeckRepository _deckRepository;
    private readonly ICardRepository _cardRepository;
    private readonly IReviewLogRepository _reviewLogRepository;
    private readonly IReviewQueueService _reviewQueueService;
    private readonly ISm2Scheduler _sm2Scheduler;
    private readonly ITextToSpeechService _ttsService;
    private readonly IDateTimeProvider _clock;
    private readonly IAutoSyncCoordinator _autoSync;

    private Guid _deckId;
    private readonly Queue<Card> _queue = new();
    private int _initialQueueCount;

    public event Func<Task>? RequestFlipAnimation;
    public event Func<Task>? RequestNextCardAnimation;

    /// <summary>Đã lưu kết quả, thẻ vừa trả lời vẫn còn trên màn hình để diễn cảnh đi khỏi.</summary>
    public event Func<ReviewRating, Task>? RequestRatedAnimation;

    [ObservableProperty]
    private Card? _currentCard;

    [ObservableProperty]
    private bool _isFlipped;

    [ObservableProperty]
    private bool _isCompleted;

    [ObservableProperty]
    private bool _isEmptyQueue;

    [ObservableProperty]
    private bool _autoSpeakOnFlip;

    [ObservableProperty]
    private int _reviewedCount;

    [ObservableProperty]
    private int _remainingCount;

    [ObservableProperty]
    private double _progressRatio;

    [ObservableProperty]
    private string _progressText = "0 / 0";

    // Dự đoán khoảng cách ôn tập tiếp theo hiển thị trên 4 nút đánh giá
    [ObservableProperty]
    private string _againIntervalLabel = AppStrings.T1Ngay;

    [ObservableProperty]
    private string _hardIntervalLabel = AppStrings.T1Ngay;

    [ObservableProperty]
    private string _goodIntervalLabel = AppStrings.T1Ngay;

    [ObservableProperty]
    private string _easyIntervalLabel = AppStrings.T4Ngay;

    // Thống kê cuối phiên học
    [ObservableProperty]
    private int _againCount;

    [ObservableProperty]
    private int _hardCount;

    [ObservableProperty]
    private int _goodCount;

    [ObservableProperty]
    private int _easyCount;

    /// <summary>Đang mở phiên. Lưu từng thẻ không tính, để ô xám không nháy giữa hai thẻ.</summary>
    [ObservableProperty]
    private bool _isOpening;

    [ObservableProperty]
    private string _ratingHint = AppStrings.KeoTheHoacChonMuc;

    public bool HasActiveCard => CurrentCard is not null && !IsCompleted && !IsEmptyQueue;

    public StudyViewModel(
        IDeckRepository deckRepository,
        ICardRepository cardRepository,
        IReviewLogRepository reviewLogRepository,
        IReviewQueueService reviewQueueService,
        ISm2Scheduler sm2Scheduler,
        ITextToSpeechService ttsService,
        IDateTimeProvider clock,
        IAutoSyncCoordinator autoSync)
    {
        _deckRepository = deckRepository;
        _cardRepository = cardRepository;
        _reviewLogRepository = reviewLogRepository;
        _reviewQueueService = reviewQueueService;
        _sm2Scheduler = sm2Scheduler;
        _ttsService = ttsService;
        if (OperatingSystem.IsAndroid()) _ttsService.Prepare(); // nạp giọng mất vài giây
        _clock = clock;
        _autoSync = autoSync;

        Title = AppStrings.OnTap;
        AutoSpeakOnFlip = Preferences.Default.Get(AutoSpeakPreferenceKey, true);
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("deckId", out var raw) &&
            Guid.TryParse(raw?.ToString(), out var parsedId))
        {
            _deckId = parsedId;
        }
    }

    partial void OnAutoSpeakOnFlipChanged(bool value)
    {
        Preferences.Default.Set(AutoSpeakPreferenceKey, value);
    }

    partial void OnCurrentCardChanged(Card? value) => OnPropertyChanged(nameof(HasActiveCard));
    partial void OnIsCompletedChanged(bool value) => OnPropertyChanged(nameof(HasActiveCard));
    partial void OnIsEmptyQueueChanged(bool value) => OnPropertyChanged(nameof(HasActiveCard));

    [RelayCommand]
    public async Task LoadSessionAsync()
    {
        if (_deckId == Guid.Empty || IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            IsOpening = CurrentCard is null;
            ErrorMessage = null;
            IsCompleted = false;
            IsEmptyQueue = false;
            IsFlipped = false;
            _queue.Clear();

            ReviewedCount = 0;
            AgainCount = 0;
            HardCount = 0;
            GoodCount = 0;
            EasyCount = 0;

            var deck = await _deckRepository.GetByIdAsync(_deckId);
            if (deck is null)
            {
                ErrorMessage = AppStrings.KhongTimThayBoTheDe;
                return;
            }

            Title = string.Format(AppStrings.OnTapFormat, deck.Name);

            var now = _clock.UtcNow;
            var allCards = await _cardRepository.GetByDeckIdAsync(_deckId);
            int newReviewedToday = await _reviewLogRepository.CountNewCardsReviewedTodayAsync(_deckId, now);

            var dailyQueue = _reviewQueueService.BuildDailyQueue(
                allCards,
                deck.DailyNewCardLimit,
                newReviewedToday,
                now);

            foreach (var card in dailyQueue)
            {
                _queue.Enqueue(card);
            }

            _initialQueueCount = _queue.Count;

            if (_queue.Count == 0)
            {
                CurrentCard = null;
                IsEmptyQueue = true;
                UpdateProgress();
                return;
            }

            MoveToNextCard();
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheKhoiTaoPhienOn);
        }
        finally
        {
            IsOpening = false;
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task FlipCardAsync()
    {
        if (CurrentCard is null || IsBusy)
        {
            return;
        }

        if (RequestFlipAnimation is not null)
        {
            await RequestFlipAnimation.Invoke();
        }
        else
        {
            IsFlipped = !IsFlipped;
        }

        if (IsFlipped && AutoSpeakOnFlip && CurrentCard is not null)
        {
            _ = _ttsService.SpeakAsync(CurrentCard.FrontText);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = MauiTextToSpeechService.CanRestart)]
    private async Task SpeakWordAsync()
    {
        if (CurrentCard is null)
        {
            return;
        }

        await _ttsService.SpeakAsync(CurrentCard.FrontText);
    }

    [RelayCommand(AllowConcurrentExecutions = MauiTextToSpeechService.CanRestart)]
    private async Task SpeakExampleAsync()
    {
        if (CurrentCard is null || string.IsNullOrWhiteSpace(CurrentCard.ExampleSentence))
        {
            return;
        }

        await _ttsService.SpeakAsync(CurrentCard.ExampleSentence);
    }

    [RelayCommand]
    private async Task RateCardAsync(ReviewRating rating)
    {
        if (CurrentCard is null || IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            _ttsService.Stop();

            var card = CurrentCard;
            var now = _clock.UtcNow;
            var reviewLog = _sm2Scheduler.ApplyReview(card, rating, now);

            await _cardRepository.UpdateAsync(card);
            await _reviewLogRepository.AddAsync(reviewLog);
            _autoSync.ScheduleSync();

            ReviewedCount++;
            switch (rating)
            {
                case ReviewRating.Again:
                    AgainCount++;
                    // Đưa lại thẻ quên về cuối hàng đợi để ôn lại trong chính phiên học này
                    _queue.Enqueue(card);
                    break;
                case ReviewRating.Hard:
                    HardCount++;
                    break;
                case ReviewRating.Good:
                    GoodCount++;
                    break;
                case ReviewRating.Easy:
                    EasyCount++;
                    break;
            }

            if (RequestRatedAnimation is not null)
            {
                await RequestRatedAnimation.Invoke(rating);
            }

            if (_queue.Count == 0)
            {
                CurrentCard = null;
                IsFlipped = false;
                IsCompleted = true;
                UpdateProgress();
                _ = Services.Energy.GuestPractice.RewardAsync();
                return;
            }

            MoveToNextCard();

            if (RequestNextCardAnimation is not null)
            {
                await RequestNextCardAnimation.Invoke();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheLuuKetQuaOn);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task FinishAsync()
    {
        _ttsService.Stop();
        if (AppShell.Main is not null)
        {
            await AppShell.Main.GoToAsync("..");
        }
    }

    public void StopAudio() => _ttsService.Stop();

    private void MoveToNextCard()
    {
        CurrentCard = _queue.Dequeue();
        IsFlipped = false;
        UpdateIntervalPreviews(CurrentCard);
        UpdateProgress();
    }

    private void UpdateIntervalPreviews(Card card)
    {
        var now = _clock.UtcNow;
        AgainIntervalLabel = FormatInterval(_sm2Scheduler.Calculate(card.RepetitionCount, card.IntervalDays, card.EaseFactor, ReviewRating.Again, now).IntervalDays);
        HardIntervalLabel = FormatInterval(_sm2Scheduler.Calculate(card.RepetitionCount, card.IntervalDays, card.EaseFactor, ReviewRating.Hard, now).IntervalDays);
        GoodIntervalLabel = FormatInterval(_sm2Scheduler.Calculate(card.RepetitionCount, card.IntervalDays, card.EaseFactor, ReviewRating.Good, now).IntervalDays);
        EasyIntervalLabel = FormatInterval(_sm2Scheduler.Calculate(card.RepetitionCount, card.IntervalDays, card.EaseFactor, ReviewRating.Easy, now).IntervalDays);
        // Bốn nút cùng một mốc thì nói lý do, nếu không người học tưởng bấm nút nào cũng như nhau
        bool alike = AgainIntervalLabel == HardIntervalLabel && HardIntervalLabel == GoodIntervalLabel;
        RatingHint = alike ? AppStrings.GapLaiNhuNhau : AppStrings.KeoTheHoacChonMuc;
    }

    private void UpdateProgress()
    {
        RemainingCount = _queue.Count + (CurrentCard is not null ? 1 : 0);
        int doneUnique = Math.Max(0, _initialQueueCount - RemainingCount);
        ProgressRatio = _initialQueueCount > 0 ? (double)doneUnique / _initialQueueCount : 1.0;
        ProgressText = $"{doneUnique} / {_initialQueueCount}";
    }

    private static string FormatInterval(int days) =>
        days switch
        {
            <= 1 => AppStrings.T1Ngay,
            < 30 => string.Format(AppStrings.StreakDays, days),
            < 365 => string.Format(AppStrings.ThangFormat2, Math.Round(days / 30.0, 1)),
            _ => string.Format(AppStrings.NamFormat, Math.Round(days / 365.0, 1))
        };
}
