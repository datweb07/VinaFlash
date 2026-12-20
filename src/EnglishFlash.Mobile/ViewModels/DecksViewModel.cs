using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishFlash.Application.Interfaces;
using EnglishFlash.Domain.Entities;
using EnglishFlash.Infrastructure.Local.Persistence;
using EnglishFlash.Mobile.Views;

namespace EnglishFlash.Mobile.ViewModels;

public partial class DecksViewModel : BaseViewModel
{
    private readonly IDeckRepository _deckRepository;
    private readonly ICardRepository _cardRepository;
    private readonly ILocalDatabaseSeeder _seeder;
    private readonly IDateTimeProvider _clock;
    private bool _hasSeeded;

    public ObservableCollection<DeckItemViewModel> Decks { get; } = new();

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private string _themeToggleText = "Dark";

    public DecksViewModel(
        IDeckRepository deckRepository,
        ICardRepository cardRepository,
        ILocalDatabaseSeeder seeder,
        IDateTimeProvider clock)
    {
        _deckRepository = deckRepository;
        _cardRepository = cardRepository;
        _seeder = seeder;
        _clock = clock;
        Title = "EnglishFlash";
        SyncThemeLabel();
    }

    [RelayCommand]
    public async Task LoadDecksAsync()
    {
        if (IsBusy)
        {
            return;
        }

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

            Decks.Clear();
            foreach (var item in items)
            {
                Decks.Add(item);
            }

            IsEmpty = Decks.Count == 0;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể tải danh sách bộ thẻ: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task CreateDeckAsync()
    {
        if (Shell.Current is null)
        {
            return;
        }

        var name = await Shell.Current.DisplayPromptAsync(
            title: "Tạo bộ thẻ mới",
            message: "Nhập tên bộ thẻ từ vựng:",
            accept: "Tạo",
            cancel: "Hủy",
            placeholder: "Ví dụ: TOEIC 700, Giao tiếp công sở...",
            maxLength: 100);

        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var description = await Shell.Current.DisplayPromptAsync(
            title: "Mô tả (tùy chọn)",
            message: "Ghi chú ngắn cho bộ thẻ này:",
            accept: "Lưu",
            cancel: "Bỏ qua",
            placeholder: "Ví dụ: Ôn mỗi tối 15 phút",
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
            await LoadDecksAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể tạo bộ thẻ: {ex.Message}";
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

        bool confirm = await Shell.Current.DisplayAlertAsync(
            "Xóa bộ thẻ",
            $"Bạn có chắc muốn xóa bộ thẻ \"{deck.Name}\" cùng {deck.TotalCards} thẻ bên trong?",
            "Xóa",
            "Hủy");

        if (!confirm)
        {
            return;
        }

        try
        {
            await _deckRepository.SoftDeleteAsync(deck.Id);
            await LoadDecksAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể xóa bộ thẻ: {ex.Message}";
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
