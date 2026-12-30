using VinaFlash.Application.Characters;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Views;

/// <summary>Hướng dẫn của một chương: từ mới và câu mẫu lấy từ chính các bài trong chương, chạm là nghe. Mở được khi mất mạng.</summary>
public sealed class UnitGuidePage : VfPage, IQueryAttributable
{
    private const int MostSentences = 8, MostWords = 24;
    private readonly ITextToSpeechService _speech = Service<ITextToSpeechService>();
    private readonly CastView _teller = new(Cast.Co, 110);
    private readonly VerticalStackLayout _content = new() { Spacing = DesignTokens.Space12 };
    private Guid _unit;

    public UnitGuidePage() : base(AppStrings.HuongDan, back: true) => Body.Add(_content);

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("unit", out var value) && Guid.TryParse(value?.ToString(), out var id)) _unit = id;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_content.Count == 0) Safely.Run(LoadAsync);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _speech.Stop();
    }

    private async Task LoadAsync()
    {
        var learning = Service<ILocalLearningRepository>();
        UnitDto? unit = null;
        foreach (var course in await learning.GetCoursesAsync())
        {
            unit = (await learning.GetCourseDetailAsync(course.Id))?.Units.FirstOrDefault(u => u.Id == _unit);
            if (unit is not null) break;
        }

        if (unit is null)
        {
            _content.Add(new EmptyState { Mood = FlashyMood.Think, Title = AppStrings.ChuaTaiDuoc, Description = AppStrings.KhongTimThayNoiDungBai });
            return;
        }

        var words = new List<VocabularyItemDto>();
        foreach (var lesson in unit.Lessons)
        {
            if (await learning.GetLessonDetailAsync(lesson.Id) is { } detail) words.AddRange(detail.Vocabulary);
        }

        words = [.. words.DistinctBy(w => w.FrontText.Trim().ToLowerInvariant())];
        var about = Styled(string.IsNullOrWhiteSpace(unit.Description) ? AppStrings.HocLanLuotTungBaiDe : unit.Description, "VfBody");
        about.VerticalOptions = LayoutOptions.Center;
        var head = new Grid { ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
        head.Add(_teller);
        head.Add(new VerticalStackLayout
        {
            Spacing = DesignTokens.Space4, VerticalOptions = LayoutOptions.Center,
            Children = { Styled(RoadmapBuilder.ShortTitle(unit.Title), "VfTitle"), about }
        }, 1);
        _content.Add(new SurfaceCard { Content = head });

        var sentences = words.Where(w => !string.IsNullOrWhiteSpace(w.ExampleSentence)).Take(MostSentences).ToList();
        if (sentences.Count > 0)
        {
            _content.Add(new SectionHeader { Title = AppStrings.CauMau });
            _content.Add(Styled(AppStrings.ChamDeNghe, "VfCaption"));
            foreach (var word in sentences) _content.Add(Spoken(word.ExampleSentence!, $"{word.FrontText}: {word.BackText}", Cast.Co));
        }

        if (words.Count > 0)
        {
            _content.Add(new SectionHeader { Title = AppStrings.TuMoi });
            foreach (var word in words.Take(MostWords)) _content.Add(Spoken(word.FrontText, word.BackText, null, word.Phonetic, new WordPicture(word.FrontText, word.BackText, 56)));
        }

        _content.Add(new PrimaryButton { Text = AppStrings.HocChuongNay, Margin = new Thickness(0, DesignTokens.Space8), Command = Safely.Command(() => Shell.Current.GoToAsync("..")) });
        _ = Motion.StaggerIn(_content.Children.OfType<VisualElement>().Take(8));
    }

    private View Spoken(string english, string? vietnamese, CastMember? who, string? phonetic = null, View? picture = null)
    {
        var text = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        var line = new SpokenLabel { Sentence = english };
        line.SetDynamicResource(StyleProperty, "VfHeading");
        text.Add(line);
        if (!string.IsNullOrWhiteSpace(phonetic)) text.Add(Styled(phonetic, "VfCaption"));
        if (!string.IsNullOrWhiteSpace(vietnamese)) text.Add(Styled(vietnamese, "VfCaption"));
        var row = new Grid { ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
        if (picture is not null) row.Add(picture);
        row.Add(text, 1);
        row.Add(new Image { Source = VfIcons.Speaker, WidthRequest = 24, HeightRequest = 24, VerticalOptions = LayoutOptions.Center }, 2);
        return VfComponent.Touchable(new SurfaceCard { Content = row }, $"{english}. {vietnamese}", () => Safely.Run(async () =>
        {
            _speech.Stop();
            if (who is null)
            {
                await _speech.SpeakAsync(english);
                return;
            }

            _teller.Line = english;
            await _speech.SpeakAsAsync(english, who);
        }));
    }
}
