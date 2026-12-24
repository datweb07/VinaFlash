using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Validators;
using VinaFlash.Domain.Entities;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public partial class CardEditorViewModel : BaseViewModel, IQueryAttributable
{
    private readonly ICardRepository _cardRepository;
    private readonly IDateTimeProvider _clock;
    private readonly IAutoSyncCoordinator _autoSync;
    private readonly CreateCardRequestValidator _createValidator = new();
    private readonly UpdateCardRequestValidator _updateValidator = new();

    private Guid _deckId;
    private Guid? _cardId;
    private Card? _existingCard;

    [ObservableProperty]
    private string _frontText = string.Empty;

    [ObservableProperty]
    private string _backText = string.Empty;

    [ObservableProperty]
    private string _phonetic = string.Empty;

    [ObservableProperty]
    private string _exampleSentence = string.Empty;

    [ObservableProperty]
    private string _notes = string.Empty;

    [ObservableProperty]
    private string _saveButtonText = AppStrings.LuuTheMoi;

    public CardEditorViewModel(ICardRepository cardRepository, IDateTimeProvider clock, IAutoSyncCoordinator autoSync)
    {
        _cardRepository = cardRepository;
        _clock = clock;
        _autoSync = autoSync;
        Title = AppStrings.ThemTheMoi;
        FrontText = string.Empty;
        BackText = string.Empty;
        Phonetic = string.Empty;
        ExampleSentence = string.Empty;
        Notes = string.Empty;
        SaveButtonText = AppStrings.LuuTheMoi;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("deckId", out var rawDeck) &&
            Guid.TryParse(rawDeck?.ToString(), out var parsedDeckId))
        {
            _deckId = parsedDeckId;
        }

        if (query.TryGetValue("cardId", out var rawCard) &&
            Guid.TryParse(rawCard?.ToString(), out var parsedCardId))
        {
            _cardId = parsedCardId;
            Title = AppStrings.ChinhSuaThe;
            SaveButtonText = AppStrings.CapNhatThe;
        }
        else
        {
            _cardId = null;
            Title = AppStrings.ThemTheMoi;
            SaveButtonText = AppStrings.LuuTheMoi;
        }
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (!_cardId.HasValue || IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            _existingCard = await _cardRepository.GetByIdAsync(_cardId.Value);
            if (_existingCard is null)
            {
                ErrorMessage = AppStrings.KhongTimThayTheDeChinh;
                return;
            }

            FrontText = _existingCard.FrontText;
            BackText = _existingCard.BackText;
            Phonetic = _existingCard.Phonetic ?? string.Empty;
            ExampleSentence = _existingCard.ExampleSentence ?? string.Empty;
            Notes = _existingCard.Notes ?? string.Empty;
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.LoiTaiTheBanThuLai);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy)
        {
            return;
        }

        ErrorMessage = null;

        try
        {
            IsBusy = true;

            if (_existingCard is null)
            {
                var request = new CreateCardRequest(
                    DeckId: _deckId,
                    FrontText: FrontText.Trim(),
                    BackText: BackText.Trim(),
                    Phonetic: NormalizeOptional(Phonetic),
                    ExampleSentence: NormalizeOptional(ExampleSentence),
                    Notes: NormalizeOptional(Notes));

                var validation = _createValidator.Validate(request);
                if (!validation.IsValid)
                {
                    ErrorMessage = string.Join("\n", validation.Errors.Select(e => e.ErrorMessage));
                    return;
                }

                var now = _clock.UtcNow;
                var newCard = new Card
                {
                    DeckId = request.DeckId,
                    FrontText = request.FrontText,
                    BackText = request.BackText,
                    Phonetic = request.Phonetic,
                    ExampleSentence = request.ExampleSentence,
                    Notes = request.Notes,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                await _cardRepository.AddAsync(newCard);
                _autoSync.ScheduleSync();
            }
            else
            {
                var request = new UpdateCardRequest(
                    FrontText: FrontText.Trim(),
                    BackText: BackText.Trim(),
                    Phonetic: NormalizeOptional(Phonetic),
                    ExampleSentence: NormalizeOptional(ExampleSentence),
                    Notes: NormalizeOptional(Notes));

                var validation = _updateValidator.Validate(request);
                if (!validation.IsValid)
                {
                    ErrorMessage = string.Join("\n", validation.Errors.Select(e => e.ErrorMessage));
                    return;
                }

                _existingCard.FrontText = request.FrontText;
                _existingCard.BackText = request.BackText;
                _existingCard.Phonetic = request.Phonetic;
                _existingCard.ExampleSentence = request.ExampleSentence;
                _existingCard.Notes = request.Notes;

                await _cardRepository.UpdateAsync(_existingCard);
            }

            if (Shell.Current is not null)
            {
                await Shell.Current.GoToAsync("..");
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheLuuTheBanThu);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (Shell.Current is not null)
        {
            await Shell.Current.GoToAsync("..");
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
