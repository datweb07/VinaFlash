using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Characters;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.RichContent;
using VinaFlash.Domain.Entities;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public sealed class StoryTokenChipViewModel
{
    public string DisplayText { get; }
    public string LookupKey { get; }
    public bool IsWord { get; }

    public StoryTokenChipViewModel(TapToTranslateTokenizer.SentenceToken token)
    {
        DisplayText = token.DisplayText;
        LookupKey = token.LookupKey;
        IsWord = token.IsWord;
    }
}

public sealed partial class StoryLineRowViewModel : ObservableObject
{
    public StoryLineDto Model { get; }
    public string Speaker => Model.Speaker;
    public string TextEn => Model.TextEn;
    public string TranslationVi => Model.TranslationVi;
    public IReadOnlyList<StoryTokenChipViewModel> WordChips { get; }

    /// <summary>Bạn đồng hành đóng vai người nói câu này.</summary>
    public CastMember Actor { get; }

    /// <summary>Bản dịch chỉ hiện khi người đọc chạm: tự đoán trước rồi mới xem.</summary>
    [ObservableProperty]
    private bool _isTranslated;

    public StoryLineRowViewModel(StoryLineDto model, CastMember actor)
    {
        Model = model;
        Actor = actor;
        WordChips = TapToTranslateTokenizer.SplitForReading(model.TextEn)
            .Select(t => new StoryTokenChipViewModel(t))
            .ToList();
    }
}

public sealed class StoryQuestionOptionRow
{
    public StoryQuestionDto Question { get; }
    public int OptionIndex { get; }
    public string OptionText { get; }

    public StoryQuestionOptionRow(StoryQuestionDto question, int optionIndex, string optionText)
    {
        Question = question;
        OptionIndex = optionIndex;
        OptionText = optionText;
    }
}

public sealed partial class StoryQuestionRowViewModel : ObservableObject
{
    /// <summary>Đúng hay sai và vì sao, hiện ngay dưới câu vừa trả lời.</summary>
    [ObservableProperty]
    private string _feedback = string.Empty;

    public StoryQuestionDto Model { get; }
    public string Prompt => Model.Prompt;
    public IReadOnlyList<StoryQuestionOptionRow> Options { get; }

    public StoryQuestionRowViewModel(StoryQuestionDto model)
    {
        Model = model;
        Options = model.Options.Select((opt, idx) => new StoryQuestionOptionRow(model, idx, opt)).ToList();
    }
}

public partial class OfflinePackRowViewModel : ObservableObject
{
    public OfflineContentPackDto Model { get; }
    public string PackId => Model.PackId;
    public string Title => Model.Title;
    public string MetaText => string.Format(AppStrings.BaiDocTuDienFormat, Model.StoryCount, Model.DictionaryCount, TapToTranslateTokenizer.FormatPackSize(Model.EstimatedBytes));

    [ObservableProperty]
    private bool _isDownloaded;

    [ObservableProperty]
    private bool _isDownloading;

    [ObservableProperty]
    private double _downloadProgress;

    [ObservableProperty]
    private string _statusLabel = AppStrings.ChuaTai;

    public bool CanDownload => !IsDownloaded && !IsDownloading;

    partial void OnIsDownloadedChanged(bool value) => OnPropertyChanged(nameof(CanDownload));
    partial void OnIsDownloadingChanged(bool value) => OnPropertyChanged(nameof(CanDownload));

    public OfflinePackRowViewModel(OfflineContentPackDto model, long downloadedBytes)
    {
        Model = model;
        _isDownloaded = downloadedBytes > 0;
        _statusLabel = downloadedBytes > 0
            ? string.Format(AppStrings.DaTaiTrenMayFormat, TapToTranslateTokenizer.FormatPackSize(downloadedBytes))
            : AppStrings.ChuaTaiVeMay;
    }
}

public partial class RichContentLibraryViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ITextToSpeechService _tts;
    private readonly IDeckRepository _deckRepository;
    private readonly ICardRepository _cardRepository;
    private readonly OfflineContentPackStore _packStore;
    private readonly IVfDialogService _dialogService;

    private Dictionary<string, DictionaryLookupDto> _activeInlineDict = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, StoryReadingDetailDto> _offlineStoryCache = new();

    [ObservableProperty]
    private string _activeTab = "Stories";

    [ObservableProperty]
    private bool _isReadingStory;

    [ObservableProperty]
    private bool _isSlowSpeed;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private DailySpotlightDto? _dailySpotlight;

    [ObservableProperty]
    private StoryReadingSummaryDto? _currentStorySummary;

    [ObservableProperty]
    private DictionaryLookupDto? _selectedWordPopup;

    [ObservableProperty]
    private string _dictionaryQuery = string.Empty;

    public ObservableCollection<StoryReadingSummaryDto> Stories { get; } = new();
    public ObservableCollection<StoryLineRowViewModel> CurrentLines { get; } = new();
    private readonly Queue<StoryLineRowViewModel> _coming = new();

    /// <summary>Còn câu chưa kể; hết rồi mới hỏi đọc hiểu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStoryTold))]
    private bool _hasMoreLines;

    public bool IsStoryTold => !HasMoreLines && CurrentQuestions.Count > 0;

    /// <summary>Vừa kể thêm một câu, trang cuộn tới đó.</summary>
    public event Action? LineTold;
    public ObservableCollection<StoryQuestionRowViewModel> CurrentQuestions { get; } = new();
    public ObservableCollection<OfflinePackRowViewModel> OfflinePacks { get; } = new();

    public bool IsStoriesListVisible => ActiveTab == "Stories" && !IsReadingStory;
    public bool IsDictionaryTab => ActiveTab == "Dictionary";
    public bool IsPacksTab => ActiveTab == "Packs";
    public bool HasDailySpotlight => DailySpotlight is not null;
    public bool HasSelectedWordPopup => SelectedWordPopup is not null;

    public ComponentTone StoriesTabTone => ActiveTab == "Stories" ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone DictTabTone => ActiveTab == "Dictionary" ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone PacksTabTone => ActiveTab == "Packs" ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone NormalSpeedTone => !IsSlowSpeed ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone SlowSpeedTone => IsSlowSpeed ? ComponentTone.Accent : ComponentTone.Neutral;

    private readonly VinaFlash.Application.Learner.IWordLookup _words;

    public RichContentLibraryViewModel(
        IApiClient apiClient,
        ITextToSpeechService tts,
        IDeckRepository deckRepository,
        ICardRepository cardRepository,
        OfflineContentPackStore packStore,
        IVfDialogService dialogService,
        VinaFlash.Application.Learner.IWordLookup words)
    {
        _words = words;
        _apiClient = apiClient;
        _tts = tts;
        _deckRepository = deckRepository;
        _cardRepository = cardRepository;
        _packStore = packStore;
        _dialogService = dialogService;
        Title = AppStrings.ThuVienDocNghe;
    }

    partial void OnActiveTabChanged(string value)
    {
        if (value != "Stories") IsReadingStory = false;
        StatusMessage = string.Empty; // câu báo và nghĩa từ của thẻ trước không nói về thẻ này
        SelectedWordPopup = null;
        OnPropertyChanged(nameof(IsStoriesListVisible));
        OnPropertyChanged(nameof(IsDictionaryTab));
        OnPropertyChanged(nameof(IsPacksTab));
        OnPropertyChanged(nameof(StoriesTabTone));
        OnPropertyChanged(nameof(DictTabTone));
        OnPropertyChanged(nameof(PacksTabTone));
    }

    partial void OnIsReadingStoryChanged(bool value) => OnPropertyChanged(nameof(IsStoriesListVisible));
    partial void OnDailySpotlightChanged(DailySpotlightDto? value) => OnPropertyChanged(nameof(HasDailySpotlight));
    partial void OnSelectedWordPopupChanged(DictionaryLookupDto? value) => OnPropertyChanged(nameof(HasSelectedWordPopup));

    partial void OnIsSlowSpeedChanged(bool value)
    {
        OnPropertyChanged(nameof(NormalSpeedTone));
        OnPropertyChanged(nameof(SlowSpeedTone));
    }

    [RelayCommand]
    private void SelectTab(string tab) => ActiveTab = tab;

    [RelayCommand]
    private void SetSpeed(string mode) => IsSlowSpeed = string.Equals(mode, "slow", StringComparison.OrdinalIgnoreCase);

    [RelayCommand]
    private void CloseWordPopup() => SelectedWordPopup = null;

    [RelayCommand]
    private void CloseStoryReader()
    {
        IsReadingStory = false;
        SelectedWordPopup = null;
        _tts.Stop();
    }

    /// <summary>Chưa đăng nhập thì thử lại bao nhiêu lần cũng vậy: nút phải đưa tới trang đăng nhập.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorTitle), nameof(ErrorAction))]
    private bool _needsSignIn;

    public string ErrorTitle => NeedsSignIn ? AppStrings.KhachThuVien : AppStrings.ChuaTaiDuocBaiDoc;
    public string ErrorAction => NeedsSignIn ? AppStrings.DangNhap : AppStrings.ThuLai2;

    [RelayCommand]
    private Task FixErrorAsync() => NeedsSignIn ? Shell.Current.GoToAsync("auth") : LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            NeedsSignIn = false;

            // Luôn nạp gói offline đã tải sẵn trên máy trước
            _offlineStoryCache.Clear();
            var localPacks = await _packStore.LoadAllPacksAsync();
            foreach (var lp in localPacks)
            {
                foreach (var st in lp.Stories) _offlineStoryCache[st.Summary.Id] = st;
                foreach (var d in lp.DictionaryEntries) _activeInlineDict[d.Word] = d;
            }

            var storiesTask = _apiClient.GetStoriesAsync();
            var spotlightTask = _apiClient.GetDailySpotlightAsync();
            var packsTask = _apiClient.GetOfflineContentPacksAsync();
            await Task.WhenAll(storiesTask, spotlightTask, packsTask);

            Stories.Clear();
            if (storiesTask.Result.IsSuccess && storiesTask.Result.Value is not null)
            {
                foreach (var s in storiesTask.Result.Value) Stories.Add(s);
            }
            else if (_offlineStoryCache.Count > 0)
            {
                foreach (var s in _offlineStoryCache.Values.Select(x => x.Summary)) Stories.Add(s);
                ErrorMessage = AppStrings.DangKhongCoMangDayLa2;
            }
            else
            {
                NeedsSignIn = storiesTask.Result.ErrorCode is "NOT_AUTHENTICATED" or "SESSION_EXPIRED" or "UNAUTHORIZED" or "HTTP_401";
                ErrorMessage = NeedsSignIn ? AppStrings.KhachThuVienMoTa : storiesTask.Result.UserMessage(AppStrings.CanCoMangBanTaiGoi);
            }

            if (spotlightTask.Result.IsSuccess && spotlightTask.Result.Value is not null)
            {
                DailySpotlight = spotlightTask.Result.Value;
            }

            OfflinePacks.Clear();
            if (packsTask.Result.IsSuccess && packsTask.Result.Value is not null)
            {
                foreach (var p in packsTask.Result.Value)
                {
                    OfflinePacks.Add(new OfflinePackRowViewModel(p, _packStore.GetDownloadedSizeBytes(p.PackId)));
                }
            }
            else
            {
                foreach (var lp in localPacks)
                {
                    OfflinePacks.Add(new OfflinePackRowViewModel(lp.Metadata, _packStore.GetDownloadedSizeBytes(lp.Metadata.PackId)));
                }
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task OpenStoryAsync(StoryReadingSummaryDto? summary)
    {
        if (summary is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;
        SelectedWordPopup = null;

        try
        {
            IsBusy = true;
            StoryReadingDetailDto? detail = null;

            var online = await _apiClient.GetStoryDetailAsync(summary.Id);
            if (online.IsSuccess && online.Value is not null)
            {
                detail = online.Value;
            }
            else if (_offlineStoryCache.TryGetValue(summary.Id, out var cached))
            {
                detail = cached;
            }

            if (detail is null)
            {
                ErrorMessage = online.UserMessage(AppStrings.CanCoMangHoacTaiGoi);
                return;
            }

            CurrentStorySummary = detail.Summary;
            foreach (var d in detail.InlineDictionary) _activeInlineDict[d.Word] = d;

            CurrentLines.Clear();
            _coming.Clear();
            var cast = Cast.Assign(detail.Lines.Select(l => l.Speaker));
            foreach (var l in detail.Lines) _coming.Enqueue(new StoryLineRowViewModel(l, cast[l.Speaker]));

            CurrentQuestions.Clear();
            foreach (var q in detail.Questions)
            {
                var (options, correct) = ChoiceShuffle.Mix(q.Options, q.CorrectIndex);
                CurrentQuestions.Add(new StoryQuestionRowViewModel(q with { Options = options, CorrectIndex = correct }));
            }

            IsReadingStory = true;
        }
        finally
        {
            IsBusy = false;
        }

        if (IsReadingStory) await NextLineAsync();
    }

    /// <summary>Kể thêm một câu và đọc luôn câu đó.</summary>
    [RelayCommand]
    private async Task NextLineAsync()
    {
        if (!_coming.TryDequeue(out var line)) return;
        CurrentLines.Add(line);
        HasMoreLines = _coming.Count > 0;
        OnPropertyChanged(nameof(IsStoryTold));
        LineTold?.Invoke();
        await PlayLineAsync(line);
    }

    [RelayCommand]
    private Task PlayLineAsync(StoryLineRowViewModel? line) => line is null
        ? Task.CompletedTask
        : _tts.SpeakAsAsync(line.TextEn, IsSlowSpeed ? line.Actor with { Rate = line.Actor.Rate * 0.65 } : line.Actor);

    [RelayCommand]
    private static void ToggleTranslation(StoryLineRowViewModel? line)
    {
        if (line is not null) line.IsTranslated = !line.IsTranslated;
    }

    [RelayCommand(AllowConcurrentExecutions = MauiTextToSpeechService.CanRestart)]
    private async Task SpeakLineAsync(string? textEn)
    {
        if (string.IsNullOrWhiteSpace(textEn)) return;
        string spoken = IsSlowSpeed
            ? string.Join(", ", textEn.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            : textEn;
        await _tts.SpeakAsync(spoken, "en-US");
    }

    [RelayCommand]
    private async Task TapWordAsync(string? word)
    {
        if (string.IsNullOrWhiteSpace(word)) return;
        StatusMessage = string.Empty;

        // Ưu tiên 0ms từ InlineDictionary (hoạt động cả offline)
        var localHit = TapToTranslateTokenizer.LookupWord(word, _activeInlineDict);
        if (localHit is not null)
        {
            SelectedWordPopup = localHit;
            return;
        }

        // Kho trên máy chủ có câu ví dụ nhưng chỉ vài chục từ; kho đi kèm app có 10.000 từ và dùng được khi mất mạng
        var asked = _apiClient.LookupDictionaryWordAsync(word);
        var own = await _words.FindAsync(word);
        if (own is not null) await Task.WhenAny(asked, Task.Delay(1500));
        var remote = own is null || asked.IsCompleted ? await asked : null;
        if (remote is { IsSuccess: true, Value: not null })
        {
            _activeInlineDict[remote.Value.Word] = remote.Value;
            SelectedWordPopup = remote.Value;
        }
        else if (own is not null)
        {
            SelectedWordPopup = new DictionaryLookupDto(own.Word, own.Phonetic ?? string.Empty, string.Empty,
                string.Join("; ", own.Senses.Take(3).Select(s => s.Meaning)), null, null, default);
        }
        else
        {
            SelectedWordPopup = null;
            StatusMessage = string.Format(AppStrings.ChuaCoMucTuDienChoFormat, word);
        }
    }

    [RelayCommand]
    private async Task SearchDictionaryAsync()
    {
        if (string.IsNullOrWhiteSpace(DictionaryQuery)) return;
        await TapWordAsync(DictionaryQuery.Trim());
    }

    [RelayCommand]
    private async Task AddWordToFlashcardsAsync(DictionaryLookupDto? entry)
    {
        if (entry is null) return;
        await AddExpressionToSm2DeckAsync(entry.Word, entry.MeaningVi, entry.Ipa, entry.ExampleEn);
        SelectedWordPopup = null;
    }

    [RelayCommand]
    private async Task AddSpotlightToFlashcardsAsync(DailyWordIdiomDto? item)
    {
        if (item is null) return;
        await AddExpressionToSm2DeckAsync(item.Expression, item.MeaningVi, item.Ipa, item.ExampleEn);
    }

    private async Task AddExpressionToSm2DeckAsync(string front, string back, string? ipa, string? example)
    {
        var decks = await _deckRepository.GetAllAsync();
        var vocabDeck = decks.FirstOrDefault(d => string.Equals(d.Name, AppStrings.TuVungDaHoc, StringComparison.OrdinalIgnoreCase));
        if (vocabDeck is null)
        {
            vocabDeck = new Deck
            {
                Name = AppStrings.TuVungDaHoc,
                Description = AppStrings.TuVungLuuTuBaiDoc
            };
            await _deckRepository.AddAsync(vocabDeck);
        }

        var existingCards = await _cardRepository.GetByDeckIdAsync(vocabDeck.Id);
        if (existingCards.Any(c => string.Equals(c.FrontText, front, StringComparison.OrdinalIgnoreCase)))
        {
            StatusMessage = string.Format(AppStrings.DaCoSanTrongBoTheFormat, front);
            return;
        }

        await _cardRepository.AddAsync(new Card
        {
            DeckId = vocabDeck.Id,
            FrontText = front,
            BackText = back,
            Phonetic = ipa,
            ExampleSentence = example
        });

        StatusMessage = string.Format(AppStrings.DaThemVaoBoTheTuFormat, front);
    }

    [RelayCommand]
    private void AnswerStoryQuestion(StoryQuestionOptionRow? choice)
    {
        if (choice is null) return;
        bool correct = choice.OptionIndex == choice.Question.CorrectIndex;
        var row = CurrentQuestions.FirstOrDefault(q => ReferenceEquals(q.Model, choice.Question));
        if (row is null) return;
        row.Feedback = correct
            ? string.Format(AppStrings.ChinhXacFormat, choice.Question.ExplanationVi)
            : string.Format(AppStrings.ChuaDungFormat, choice.Question.ExplanationVi);
    }

    [RelayCommand]
    private async Task DownloadPackAsync(OfflinePackRowViewModel? row)
    {
        if (row is null || row.IsDownloading) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        try
        {
            row.IsDownloading = true;
            row.DownloadProgress = 0.25;
            row.StatusLabel = AppStrings.DangTaiGoi;

            var res = await _apiClient.DownloadOfflineContentPackAsync(row.PackId);
            if (!res.IsSuccess || res.Value is null)
            {
                row.StatusLabel = AppStrings.TaiThatBai;
                ErrorMessage = res.UserMessage(AppStrings.ChuaTaiDuocGoi);
                return;
            }

            row.DownloadProgress = 0.75;
            row.StatusLabel = AppStrings.DangLuuVaoBoNhoMay;

            long savedBytes = await _packStore.SavePackAsync(res.Value);
            row.DownloadProgress = 1.0;
            row.IsDownloaded = true;
            row.StatusLabel = string.Format(AppStrings.DaTaiTrenMayFormat, TapToTranslateTokenizer.FormatPackSize(savedBytes));
            StatusMessage = string.Format(AppStrings.DaTaiXongBanCoTheFormat, row.Title);
        }
        finally
        {
            row.IsDownloading = false;
        }
    }

    [RelayCommand]
    private async Task DeletePackAsync(OfflinePackRowViewModel? row)
    {
        if (row is null || !row.IsDownloaded) return;

        bool confirm = await _dialogService.ConfirmAsync(
            AppStrings.XoaGoiDaTai,
            string.Format(AppStrings.XoaKhoiBoNhoMayDeFormat, row.Title),
            confirmText: AppStrings.XoaGoi,
            cancelText: AppStrings.GiuLai,
            isDanger: true);
        if (!confirm) return;

        _packStore.DeletePack(row.PackId);
        row.IsDownloaded = false;
        row.DownloadProgress = 0;
        row.StatusLabel = AppStrings.ChuaTaiVeMay;
        StatusMessage = string.Format(AppStrings.DaXoaGoiFormat, row.Title);
    }

    [RelayCommand]
    private async Task GoBackAsync()
    {
        if (IsReadingStory)
        {
            CloseStoryReader();
            return;
        }
        await Shell.Current.GoToAsync("..");
    }
}
