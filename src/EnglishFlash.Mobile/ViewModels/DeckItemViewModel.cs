namespace EnglishFlash.Mobile.ViewModels;

public sealed record DeckItemViewModel(
    Guid Id,
    string Name,
    string? Description,
    int DailyNewCardLimit,
    int TotalCards,
    int DueCards,
    int NewCards);
