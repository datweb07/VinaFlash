using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

/// <summary>Tab Luyện tập: mọi lối ôn lại và luyện kỹ năng.</summary>
public sealed class PracticePage : VfPage
{
    private readonly DecksViewModel _decks;
    private readonly IApiClient _api;
    private readonly ListRow _cards;
    private readonly ListRow _tutor;

    public PracticePage(DecksViewModel decks, IApiClient api)
        : base(AppStrings.TabPractice, profile: true, tab: AppTab.Practice)
    {
        _decks = decks;
        _api = api;
        _cards = Row("ic_book.png", AppStrings.PracticeDecks, "decks");
        _tutor = Row("flashy_hello.png", AppStrings.PracticeTutor, "ai-tutor");
        _tutor.IsVisible = false;

        Body.Add(_cards);
        Body.Add(Row("shield.png", AppStrings.PracticeCenter, "practice-center"));
        Body.Add(new SectionHeader { Title = AppStrings.PracticeSkills });
        Body.Add(Row("flashy_cheer.png", AppStrings.PracticeSpeak, "shadowing"));
        Body.Add(new SectionHeader { Title = AppStrings.PracticeExplore });
        Body.Add(Row("ic_book.png", AppStrings.PracticeLibrary, "rich-content"));
        Body.Add(Row("tab_league.png", AppStrings.PracticeStats, "stats"));
        Body.Add(_tutor);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _decks.LoadDecksCommand.ExecuteAsync(null);
        _cards.BadgeCount = _decks.Decks.Sum(d => d.DueCards);

        // Gia sư chỉ hiện khi máy chủ bật
        try
        {
            var status = await _api.GetAiTutorStatusAsync();
            _tutor.IsVisible = status.IsSuccess && status.Value is { IsFeatureEnabled: true, IsEmergencyDisabled: false };
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            _tutor.IsVisible = false;
        }
    }
}
