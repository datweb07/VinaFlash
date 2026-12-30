using VinaFlash.Application.Energy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

/// <summary>Tab Luyện tập (mục 6.2): ôn hôm nay, củng cố, kỹ năng, khám phá.</summary>
public sealed class PracticePage : VfPage
{
    private readonly DecksViewModel _decks;
    private readonly IApiClient _api;
    private readonly IHomeSnapshotService _home;
    private readonly ListRow _cards;
    private readonly ListRow _mistakes;
    private readonly ListRow _tutor;
    private readonly PrimaryButton _start;
    private readonly Label _xpHint;
    private readonly Label _energy = Styled(string.Empty, "VfLabel");
    private readonly SurfaceCard _word = new() { IsVisible = false };
    private readonly VerticalStackLayout _more = new() { Spacing = 12 };

    public PracticePage(DecksViewModel decks, IApiClient api, IHomeSnapshotService home)
        : base(AppStrings.TabPractice, profile: true, tab: AppTab.Practice)
    {
        (_decks, _api, _home) = (decks, api, home);
        _mistakes = Row(VfIcons.Mistakes, AppStrings.LoiSaiCanSua, "practice-center?start=mistakes");
        _cards = Row(VfIcons.Decks, AppStrings.PracticeDecks, "decks");
        _tutor = Row(VfIcons.Bong, AppStrings.NoiChuyenVoiBong, "ai-tutor");
        _tutor.IsVisible = false;
        _start = new PrimaryButton { Text = AppStrings.BatDau, IsShiny = true, Command = new Command(() => Go("practice-center?start=daily")) };
        _xpHint = Styled(string.Empty, "VfCaption");
        _xpHint.IsVisible = false;
        _energy.IsVisible = false;

        Body.Add(new SurfaceCard
        {
            Content = new VerticalStackLayout
            {
                Spacing = 12,
                Children =
                {
                    new FlashyView(96, FlashyMood.Listen) { HorizontalOptions = LayoutOptions.Center },
                    Styled(AppStrings.OnTapHomNay, "VfTitle"),
                    _energy,
                    _start,
                    _xpHint
                }
            }
        });

        // Bông nằm ngay dưới nút ôn tập: từ tab Luyện tập chỉ một chạm
        Body.Add(_tutor);
        Body.Add(_word);
        Body.Add(_more);

        Body.Add(new SectionHeader { Title = AppStrings.CungCo });
        Body.Add(_mistakes);
        Body.Add(_cards);

        Body.Add(new SectionHeader { Title = AppStrings.PracticeSkills });
        Body.Add(Row(VfIcons.Listening, AppStrings.Nghe, "practice-center?skill=Listening"));
        Body.Add(Row(VfIcons.Pronunciation, AppStrings.PracticeSpeak, "shadowing"));
        Body.Add(Row(VfIcons.SpeechSounds, AppStrings.BangAm, "sounds"));

        Body.Add(new SectionHeader { Title = AppStrings.PracticeExplore });
        Body.Add(Row(VfIcons.Story, AppStrings.TruyenNgan, "rich-content?tab=Stories"));
        Body.Add(Row(VfIcons.Dictionary, AppStrings.TuDien, "rich-content?tab=Dictionary"));
        Body.Add(Row(VfIcons.Stats, AppStrings.PracticeStats, "stats"));
    }

    /// <summary>Vài mục đang mở, còn lại nằm sau "Xem tất cả" để trang không thành một danh sách dài.</summary>
    private void ShowMore()
    {
        var gate = Service<Services.Learner.LearnerGate>();
        _more.Clear();
        if (!Services.Learner.LearnerEntries.All.Any(e => gate.IsOn(e.Feature))) return;
        _more.Add(new SectionHeader { Title = AppStrings.HocKieuKhac });
        foreach (var entry in Services.Learner.LearnerEntries.All.Where(e => gate.IsShown(e.Feature)).Take(4)) _more.Add(Row(entry.Icon, entry.Title, entry.Route));
        _more.Add(Row(VfIcons.SeeAll, AppStrings.XemTatCa, "corner"));
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        ShowMore();
        Safely.Run(AppearAsync);
    }

    private async Task AppearAsync()
    {
        try
        {
            await ShowEnergyAsync();
            await _decks.LoadDecksCommand.ExecuteAsync(null);
            _cards.BadgeCount = _decks.Decks.Sum(d => d.DueCards);
            await ShowWordOfDayAsync();

            // Máy chủ nói tắt thì ẩn. Khách chưa có dữ liệu thì vẫn thấy Bông, vào trong sẽ được mời đăng nhập.
            bool? open = (await _home.RefreshAsync() ?? await _home.GetCachedAsync())?.AiTutorEnabled;
            _tutor.IsVisible = open != false;
            Services.Plans.PlanStore.HearAi(open == true);

            var overview = await _api.GetPracticeOverviewAsync();
            _mistakes.BadgeCount = overview.IsSuccess ? overview.Value?.UnresolvedMistakesCount ?? 0 : 0;
            ShowXp(overview.IsSuccess ? overview.Value : null);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    /// <summary>Người hết năng lượng thấy ngay ở đây có lối nhận thêm miễn phí.</summary>
    private async Task ShowEnergyAsync()
    {
        var energy = await IPlatformApplication.Current!.Services.GetRequiredService<IEnergyClient>().GetAsync();
        _energy.IsVisible = energy is { Enabled: true, IsUnlimited: false, PracticeRewardsLeft: > 0 };
        _energy.Text = string.Format(AppStrings.MoiLuotOnFormat, energy.PracticeReward, energy.PracticeRewardsLeft);
    }

    /// <summary>Số XP tối đa phiên này còn nhận được. Khách hay mất mạng không được cộng nên không ghi.</summary>
    private void ShowXp(PracticeOverviewDto? overview)
    {
        int xp = overview is null ? 0 : PracticeRewardCalculator.Calculate(5, 1, 1, overview.PracticeXpEarnedToday, 0).XpAwarded;
        _start.Text = xp > 0 ? string.Format(AppStrings.BatDauXpFormat, xp) : AppStrings.BatDau;
        _xpHint.Text = xp > 0 ? AppStrings.TraLoiDungHetDeNhan : AppStrings.HomNayBanDaNhanDu;
        _xpHint.IsVisible = overview is not null;
    }

    private async Task ShowWordOfDayAsync()
    {
        var learning = IPlatformApplication.Current!.Services.GetRequiredService<ILocalLearningRepository>();
        var word = WordOfDay.Pick(await learning.GetAllVocabularyAsync(), w => w.FrontText, DateOnly.FromDateTime(DateTime.Now));
        _word.IsVisible = word is not null;
        if (word is null) return;

        var speech = IPlatformApplication.Current.Services.GetRequiredService<ITextToSpeechService>();
        _word.Content = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                Styled(AppStrings.TuCuaNgay, "VfCaption"),
                Styled(word.FrontText, "VfTitle"),
                Styled(string.IsNullOrWhiteSpace(word.Phonetic) ? word.BackText : $"{word.Phonetic} · {word.BackText}", "VfBody"),
                new OutlinedButton { Text = AppStrings.Nghe, IsCompact = true, Tone = ComponentTone.Accent, HorizontalOptions = LayoutOptions.Start, Command = Safely.Command(async () => await speech.SpeakAsync(word.FrontText)) }
            }
        };
    }
}
