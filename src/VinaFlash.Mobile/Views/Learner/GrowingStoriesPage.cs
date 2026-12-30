using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Stories;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Kho truyện lớn dần, mỗi truyện ghi rõ hôm nay đã là tiếng Anh bao nhiêu phần trăm.</summary>
public sealed class GrowingStoriesPage : RoundPage
{
    public GrowingStoriesPage() : base(AppStrings.TruyenLonDan)
    {
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(LoadAsync);
    }

    private async Task LoadAsync()
    {
        if (ShowClosed(LearnerFeatures.GrowingStory)) return;
        var list = await Service<StoryService>().ListAsync();
        Stage.Clear();
        Stage.Add(Styled(AppStrings.TruyenLonDanMoTa, "VfBody"));
        foreach (var (story, percent, last) in list)
        {
            string state = string.Format(AppStrings.TruyenPhanTramFormat, percent) + (last?.Finished == true ? " · " + AppStrings.DaDocMotLan : string.Empty);
            var card = new SurfaceCard
            {
                Content = new VerticalStackLayout
                {
                    Spacing = DesignTokens.Space8,
                    Children =
                    {
                        new StoryCover(story.Id), Styled(story.Title, "VfHeading"), Styled(story.Teaser, "VfBody"),
                        new VfProgressBar { Progress = percent / 100.0, Tone = ComponentTone.Accent }, Styled(state, "VfCaption")
                    }
                }
            };
            Stage.Add(VfComponent.Touchable(card, $"{story.Title}. {story.Teaser} {state}", () => Go($"growing-story?id={story.Id}")));
        }
    }
}
