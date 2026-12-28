using System.Globalization;
using VinaFlash.Application.Characters;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner.Teach;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Nhật ký của Nghé, trang mới nhất ở trên. Trang đầu ngắn ngủn, càng về sau càng dài.</summary>
public sealed class DiaryPageView : VfPage
{
    private const int FirstPages = 30;

    public DiaryPageView() : base(AppStrings.NhatKyCuaNghe, back: true) => Safely.Run(LoadAsync);

    private async Task LoadAsync()
    {
        var pages = (await Service<TeachService>().DiaryAsync()).Reverse().ToList();
        if (pages.Count == 0)
        {
            Body.Add(new EmptyState { Title = AppStrings.NhatKyConTrong, Description = AppStrings.NhatKyConTrongMoTa, ActionText = AppStrings.DayNghe, ActionCommand = new Command(() => Go("../teach")) });
            return;
        }

        Add(pages, 0);
    }

    private void Add(List<Application.Learner.LearnerEntry<DiaryPage>> pages, int from)
    {
        var speech = Service<ITextToSpeechService>();
        foreach (var page in pages.Skip(from).Take(FirstPages))
        {
            var lines = new VerticalStackLayout { Spacing = DesignTokens.Space12 };
            foreach (var line in page.Value.Lines) lines.Add(Line(line, speech));
            var day = DateOnly.ParseExact(page.Key, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            Body.Add(new SectionHeader { Title = string.Format(page.Value.Alone ? AppStrings.NgayTuVietFormat : AppStrings.TrangNgayFormat, day.ToString("d/M/yyyy", CultureInfo.InvariantCulture)) });
            Body.Add(new SurfaceCard { Content = lines });
        }

        if (pages.Count <= from + FirstPages) return;
        OutlinedButton more = null!;
        more = new OutlinedButton
        {
            Text = AppStrings.XemThem, Tone = ComponentTone.Accent,
            Command = new Command(() =>
            {
                Body.Remove(more);
                Add(pages, from + FirstPages);
            })
        };
        Body.Add(more);
    }

    /// <summary>Một câu của Nghé: chạm để nghe.</summary>
    public static View Line(DiaryLine line, ITextToSpeechService speech)
    {
        var text = new VerticalStackLayout { Children = { Styled(line.En, "VfHeading"), Styled(line.Vi, "VfCaption") } };
        return VfComponent.Touchable(text, $"{line.En} {line.Vi}", () => Safely.Run(() => speech.SpeakAsAsync(line.En, Cast.Nghe)));
    }
}
