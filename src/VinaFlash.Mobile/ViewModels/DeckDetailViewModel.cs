using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Views;

namespace VinaFlash.Mobile.ViewModels;

public partial class DeckDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly IDeckRepository _deckRepository;
    private readonly ICardRepository _cardRepository;
    private readonly IDateTimeProvider _clock;
    private readonly IAutoSyncCoordinator _autoSync;
    private readonly IVfDialogService _dialogService;

    private Guid _deckId;
    private List<Card> _allCards = new();

    public ObservableCollection<Card> FilteredCards { get; } = new();

    [ObservableProperty]
    private string _deckDescription = string.Empty;

    [ObservableProperty]
    private int _dailyNewCardLimit = Deck.DefaultDailyNewCardLimit;

    [ObservableProperty]
    private int _totalCards;

    [ObservableProperty]
    private int _dueCards;

    [ObservableProperty]
    private int _newCards;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _isEmpty;

    public DeckDetailViewModel(
        IDeckRepository deckRepository,
        ICardRepository cardRepository,
        IDateTimeProvider clock,
        IAutoSyncCoordinator autoSync,
        IVfDialogService dialogService)
    {
        _deckRepository = deckRepository;
        _cardRepository = cardRepository;
        _clock = clock;
        _autoSync = autoSync;
        _dialogService = dialogService;
        DeckDescription = string.Empty;
        DailyNewCardLimit = Deck.DefaultDailyNewCardLimit;
        SearchText = string.Empty;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("deckId", out var raw) &&
            Guid.TryParse(raw?.ToString(), out var parsedId))
        {
            _deckId = parsedId;
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        ApplySearchFilter();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_deckId == Guid.Empty || IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            var deck = await _deckRepository.GetByIdAsync(_deckId);
            if (deck is null)
            {
                ErrorMessage = "Không tìm thấy bộ thẻ này.";
                return;
            }

            Title = deck.Name;
            DeckDescription = deck.Description ?? "Chưa có mô tả";
            DailyNewCardLimit = deck.DailyNewCardLimit;

            var cards = await _cardRepository.GetByDeckIdAsync(_deckId);
            _allCards = cards.ToList();

            var now = _clock.UtcNow;
            TotalCards = _allCards.Count;
            DueCards = _allCards.Count(c => c.IsDue(now));
            NewCards = _allCards.Count(c => c.IsNew);

            ApplySearchFilter();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Lỗi tải danh sách thẻ: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddCardAsync()
    {
        if (Shell.Current is null || _deckId == Guid.Empty)
        {
            return;
        }

        await Shell.Current.GoToAsync($"{nameof(CardEditorPage)}?deckId={_deckId}");
    }

    [RelayCommand]
    private async Task EditCardAsync(Card? card)
    {
        if (card is null || Shell.Current is null)
        {
            return;
        }

        await Shell.Current.GoToAsync($"{nameof(CardEditorPage)}?deckId={_deckId}&cardId={card.Id}");
    }

    [RelayCommand]
    private async Task DeleteCardAsync(Card? card)
    {
        if (card is null || Shell.Current is null)
        {
            return;
        }

        bool confirm = await _dialogService.ConfirmAsync(
            title: "Xóa thẻ từ vựng?",
            message: $"Bạn có chắc muốn xóa từ \"{card.FrontText}\" khỏi bộ thẻ này?",
            confirmText: "Xóa",
            cancelText: "Hủy",
            isDanger: true);

        if (!confirm)
        {
            return;
        }

        try
        {
            await _cardRepository.SoftDeleteAsync(card.Id);
            _autoSync.ScheduleSync();
            await LoadAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể xóa thẻ: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task EditDeckSettingsAsync()
    {
        if (Shell.Current is null || _deckId == Guid.Empty)
        {
            return;
        }

        var deck = await _deckRepository.GetByIdAsync(_deckId);
        if (deck is null)
        {
            return;
        }

        var newName = await Shell.Current.DisplayPromptAsync(
            "Sửa tên bộ thẻ",
            "Tên bộ thẻ:",
            accept: "Tiếp tục",
            cancel: "Hủy",
            initialValue: deck.Name,
            maxLength: 100);

        if (string.IsNullOrWhiteSpace(newName))
        {
            return;
        }

        var limitText = await Shell.Current.DisplayPromptAsync(
            "Giới hạn thẻ mới / ngày",
            "Nhập số từ mới tối đa mỗi ngày (1 - 200):",
            accept: "Lưu",
            cancel: "Giữ nguyên",
            initialValue: deck.DailyNewCardLimit.ToString(),
            keyboard: Keyboard.Numeric);

        if (int.TryParse(limitText, out int parsedLimit) && parsedLimit is >= 1 and <= 200)
        {
            deck.DailyNewCardLimit = parsedLimit;
        }

        deck.Name = newName.Trim();
        await _deckRepository.UpdateAsync(deck);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task StartStudyAsync()
    {
        if (Shell.Current is null || _deckId == Guid.Empty)
        {
            return;
        }

        await Shell.Current.GoToAsync($"{nameof(StudyPage)}?deckId={_deckId}");
    }

    private void ApplySearchFilter()
    {
        IEnumerable<Card> query = _allCards;
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var keyword = SearchText.Trim();
            query = query.Where(c =>
                c.FrontText.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                c.BackText.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        FilteredCards.Clear();
        foreach (var card in query)
        {
            FilteredCards.Add(card);
        }

        IsEmpty = FilteredCards.Count == 0;
    }
}
