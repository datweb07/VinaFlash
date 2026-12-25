using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Views;

namespace VinaFlash.Mobile.ViewModels;

public partial class DecksViewModel : BaseViewModel
{
    private readonly IDeckRepository _deckRepository;
    private readonly ICardRepository _cardRepository;
    private readonly ILocalLearningRepository _learningRepository;
    private readonly ILocalDatabaseSeeder _seeder;
    private readonly IDateTimeProvider _clock;
    private readonly IAutoSyncCoordinator _autoSync;
    private readonly IVfDialogService _dialogService;
    private bool _hasSeeded;

    public ObservableCollection<DeckItemViewModel> Decks { get; } = new();

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private int _currentStreak;

    [ObservableProperty]
    private int _totalXp;

    [ObservableProperty]
    private int _heartsCount = 5;

    [ObservableProperty]
    private DeckItemViewModel? _featuredDeck;

    [ObservableProperty]
    private bool _hasFeaturedDeck;

    [ObservableProperty]
    private string _featuredDeckSummary = AppStrings.SanSangThuTriNhoVoi;

    [ObservableProperty]
    private string _themeToggleText = "Dark";

    public DecksViewModel(
        IDeckRepository deckRepository,
        ICardRepository cardRepository,
        ILocalLearningRepository learningRepository,
        ILocalDatabaseSeeder seeder,
        IDateTimeProvider clock,
        IAutoSyncCoordinator autoSync,
        IVfDialogService dialogService)
    {
        _deckRepository = deckRepository;
        _cardRepository = cardRepository;
        _learningRepository = learningRepository;
        _seeder = seeder;
        _clock = clock;
        _autoSync = autoSync;
        _dialogService = dialogService;
        Title = AppStrings.OnTap;
        SyncThemeLabel();
    }

    // Đóng hộp thoại xóa làm trang tự tải lại, trùng lúc với lần tải sau khi xóa
    private readonly ReloadGate _reload = new();

    [RelayCommand]
    public Task LoadDecksAsync() => _reload.RunAsync(ReadDecksAsync);

    private async Task ReadDecksAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;

            if (!_hasSeeded)
            {
                await _seeder.SeedAsync();
                _hasSeeded = true;
            }

            var decks = await _deckRepository.GetAllAsync();
            var now = _clock.UtcNow;
            var items = new List<DeckItemViewModel>(decks.Count);

            foreach (var deck in decks)
            {
                var cards = await _cardRepository.GetByDeckIdAsync(deck.Id);
                int dueCount = cards.Count(c => c.IsDue(now));
                int newCount = cards.Count(c => c.IsNew);

                items.Add(new DeckItemViewModel(
                    Id: deck.Id,
                    Name: deck.Name,
                    Description: deck.Description,
                    DailyNewCardLimit: deck.DailyNewCardLimit,
                    TotalCards: cards.Count,
                    DueCards: dueCount,
                    NewCards: newCount));
            }

            var stats = await _learningRepository.GetProfileStatsAsync();
            CurrentStreak = stats.CurrentStreak;
            TotalXp = stats.TotalXp;

            Decks.Clear();
            foreach (var item in items)
            {
                Decks.Add(item);
            }

            IsEmpty = Decks.Count == 0;
            FeaturedDeck = items.FirstOrDefault(d => d.DueCards > 0) ?? items.FirstOrDefault();
            HasFeaturedDeck = FeaturedDeck is not null;
            if (FeaturedDeck is not null)
            {
                int count = FeaturedDeck.DueCards > 0 ? FeaturedDeck.DueCards : FeaturedDeck.TotalCards;
                FeaturedDeckSummary = FeaturedDeck.DueCards > 0
                    ? string.Format(AppStrings.BanCoTuCanOnHomFormat, count)
                    : string.Format(AppStrings.BoTheGomTuVungChamFormat, count);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheTaiDanhSachBo);
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task StudyFeaturedDeckAsync()
    {
        if (FeaturedDeck is null || Shell.Current is null) return;
        await Shell.Current.GoToAsync($"{nameof(StudyPage)}?deckId={FeaturedDeck.Id}");
    }

    [RelayCommand]
    private async Task CreateDeckAsync()
    {
        if (Shell.Current is null)
        {
            return;
        }

        var name = await _dialogService.PromptAsync(
            AppStrings.TaoBoTheMoi,
            AppStrings.NhapTenBoTheTuVung,
            AppStrings.Tao,
            placeholder: AppStrings.ViDuToeic700GiaoTiep,
            maxLength: 100);

        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var description = await _dialogService.PromptAsync(
            AppStrings.MoTaTuyChon,
            AppStrings.GhiChuNganChoBoThe,
            AppStrings.Luu,
            AppStrings.BoQua,
            placeholder: AppStrings.ViDuOnMoiToi15,
            maxLength: 500);

        try
        {
            var now = _clock.UtcNow;
            var deck = new Deck
            {
                Name = name.Trim(),
                Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                DailyNewCardLimit = Deck.DefaultDailyNewCardLimit,
                CreatedAt = now,
                UpdatedAt = now
            };

            await _deckRepository.AddAsync(deck);
            _autoSync.ScheduleSync();
            await LoadDecksAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheTaoBoTheBan);
        }
    }

    [RelayCommand]
    private async Task OpenDeckAsync(DeckItemViewModel? deck)
    {
        if (deck is null || Shell.Current is null)
        {
            return;
        }

        await Shell.Current.GoToAsync($"{nameof(DeckDetailPage)}?deckId={deck.Id}");
    }

    [RelayCommand]
    private async Task DeleteDeckAsync(DeckItemViewModel? deck)
    {
        if (deck is null || Shell.Current is null)
        {
            return;
        }

        bool confirm = await _dialogService.ConfirmAsync(
            title: AppStrings.XoaBoThe,
            message: string.Format(AppStrings.BanCoChacMuonXoaBoFormat, deck.Name, deck.TotalCards),
            confirmText: AppStrings.Xoa,
            cancelText: AppStrings.Cancel,
            isDanger: true);

        if (!confirm)
        {
            return;
        }

        try
        {
            await _deckRepository.SoftDeleteAsync(deck.Id);
            _autoSync.ScheduleSync();
            await LoadDecksAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheXoaBoTheBan);
        }
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        if (Microsoft.Maui.Controls.Application.Current is null)
        {
            return;
        }

        var current = Microsoft.Maui.Controls.Application.Current.RequestedTheme;
        Microsoft.Maui.Controls.Application.Current.UserAppTheme =
            current == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;

        SyncThemeLabel();
    }

    private void SyncThemeLabel()
    {
        var current = Microsoft.Maui.Controls.Application.Current?.RequestedTheme ?? AppTheme.Light;
        ThemeToggleText = current == AppTheme.Dark ? "Light" : "Dark";
    }
}
