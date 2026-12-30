using VinaFlash.Application.Effects;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Stories;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Đọc một truyện trộn hai thứ tiếng. Đoạn vừa đổi sang tiếng Anh sáng lên một lần rồi thôi.</summary>
public sealed class GrowingStoryPage : RoundPage, IQueryAttributable
{
    // Bảng nghĩa từng cụm bỏ dấu câu ở hai đầu
    private static readonly char[] Marks = ['.', ',', '!', '?', '"', '“', '”', ' '];

    private const double Glow = 2600;

    private readonly StoryService _stories = Service<StoryService>();
    private readonly List<Span> _fresh = [];
    private ShownStory? _shown;

    public GrowingStoryPage() : base(AppStrings.TruyenLonDan)
    {
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (_shown is null && GrowingStories.Find(query.TryGetValue("id", out object? id) ? id?.ToString() : null) is { } story) Safely.Run(() => OpenAsync(story));
    }

    private async Task OpenAsync(GrowingStory story)
    {
        if (ShowClosed(LearnerFeatures.GrowingStory)) return;
        Rename(story.Title);
        var shown = _shown = await _stories.OpenAsync(story);
        await Service<ILearnerStore>().CountAsync(LearnerFeatures.GrowingStory);

        var book = new VfLottieView("storybook") { WidthRequest = 160, HeightRequest = 120, HorizontalOptions = LayoutOptions.Center };
        book.Hold("idle_closed");
        var views = new List<View>
        {
            book,
            Styled(shown.LastPercent is { } last && last != shown.Percent ? string.Format(AppStrings.TruyenLanTruocFormat, shown.Percent, last) : string.Format(AppStrings.TruyenHomNayFormat, shown.Percent), "VfHeading"),
            new VfProgressBar { Progress = shown.Percent / 100.0, Tone = ComponentTone.Accent },
            Styled(AppStrings.TruyenCachDoc, "VfCaption")
        };
        foreach (var paragraph in shown.Paragraphs)
        {
            var block = new VerticalStackLayout { Spacing = 0, Margin = new Thickness(0, DesignTokens.Space8, 0, 0) };
            foreach (var sentence in paragraph) block.Add(Sentence(sentence));
            views.Add(block);
        }

        views.Add(new PrimaryButton { Text = AppStrings.DocXong, Command = Safely.Command(() => FinishAsync(shown)) });
        Show([.. views]);
        _ = book.PlayAsync("open");
        if (_fresh.Count > 0) _ = GlowAsync();
    }

    private async Task GlowAsync()
    {
        await Task.Delay(500);
        var light = ThemeTokenHelper.Themed("SecondarySoft");
        await Motion.Tint(Stage, "fresh", light, light.WithAlpha(0), color => { foreach (var span in _fresh) span.BackgroundColor = color; }, Glow);
    }

    private View Sentence(ShownSentence sentence)
    {
        var text = new FormattedString();
        if (sentence.IsWhole)
        {
            text.Spans.Add(Mark(new Span { Text = sentence.Source.English, TextColor = ThemeTokenHelper.Themed("SecondaryText"), FontFamily = "NunitoBold" }, sentence.Chunks.Any(c => c.Look == ChunkLook.Fresh)));
        }
        else
        {
            foreach (var chunk in sentence.Chunks)
            {
                bool english = chunk.Look != ChunkLook.Native;
                var span = new Span
                {
                    Text = chunk.Text, TextColor = ThemeTokenHelper.Themed(english ? "SecondaryText" : "TextPrimary"), FontFamily = english ? "NunitoBold" : "NunitoRegular",
                    TextDecorations = chunk.Look == ChunkLook.New ? TextDecorations.Underline : TextDecorations.None
                };
                text.Spans.Add(Mark(span, chunk.Look == ChunkLook.Fresh));
                text.Spans.Add(new Span { Text = " " });
            }
        }

        var label = Styled(string.Empty, "VfBody");
        label.FormattedText = text;
        label.LineHeight = 1.4;
        var line = new ContentView { Content = label, Padding = new Thickness(0, DesignTokens.Space8), MinimumHeightRequest = 48 };
        string read = sentence.IsWhole ? sentence.Source.English : string.Join(' ', sentence.Chunks.Select(c => c.Text));
        return VfComponent.Touchable(line, read, () => Safely.Run(() => ExplainAsync(sentence.Source)));
    }

    private Span Mark(Span span, bool fresh)
    {
        if (fresh) _fresh.Add(span);
        return span;
    }

    /// <summary>Chạm một câu: đọc to, hiện từng cụm hai thứ tiếng và các từ có thể lưu.</summary>
    private async Task ExplainAsync(StorySentence sentence)
    {
        Safely.Run(() => Speech.SpeakAsync(sentence.English));
        var words = await _stories.WordsAsync(sentence);
        var body = new VerticalStackLayout { Spacing = DesignTokens.Space12 };
        var head = new Grid { ColumnSpacing = DesignTokens.Space8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        head.Add(Styled(sentence.English, "VfHeading"));
        head.Add(SpeakButton(sentence.English), 1);
        body.Add(head);
        body.Add(Styled(sentence.Vietnamese, "VfBody"));
        body.Add(new SectionHeader { Title = AppStrings.TungCum });
        foreach (var chunk in sentence.Chunks) body.Add(Styled($"{chunk.En.Trim(Marks)}: {chunk.Vi.Trim(Marks)}", "VfBody"));
        foreach (var word in words) body.Add(WordRow(word, sentence.English));
        await Service<IVfOverlayService>().SheetAsync(AppStrings.NghiaCuaCau, null, new ScrollView { Content = body, MaximumHeightRequest = 480 });
        Speech.Stop();
    }

    private View WordRow(StoryWord word, string sentence)
    {
        var row = new Grid { ColumnSpacing = DesignTokens.Space8, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        row.Add(new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { Styled($"{word.Word} {word.Phonetic}", "VfHeading"), Styled(word.Meaning, "VfCaption") } });
        if (word.Saved)
        {
            var saved = Styled(AppStrings.DaCoTrongThe, "VfCaption");
            saved.VerticalOptions = LayoutOptions.Center;
            row.Add(saved, 1);
            return row;
        }

        OutlinedButton save = null!;
        save = new OutlinedButton
        {
            Text = AppStrings.LuuTu, IsCompact = true, Tone = ComponentTone.Accent, VerticalOptions = LayoutOptions.Center,
            Command = Safely.Command(async () =>
            {
                save.IsEnabled = false;
                Toast(await _stories.SaveWordAsync(word, sentence) ? AppStrings.DaLuuTu : AppStrings.TuDaCo);
                SyncSoon();
            })
        };
        SemanticProperties.SetDescription(save, string.Format(AppStrings.LuuMotTuFormat, word.Word));
        row.Add(save, 1);
        return row;
    }

    private async Task FinishAsync(ShownStory shown)
    {
        await _stories.FinishAsync(shown);
        SyncSoon();
        Sound.Play(SoundEffect.AllDone);
        Haptic.Play(HapticEffect.Milestone);
        var words = (await _stories.LookupAsync(shown.NewWords)).Where(w => !w.Saved).ToList();
        var views = new List<View>
        {
            new FlashyView(130, FlashyMood.Read) { HorizontalOptions = LayoutOptions.Center },
            Centered(AppStrings.HetTruyenTitle, "VfTitle"), Centered(AppStrings.HetTruyenMoTa, "VfBody")
        };
        if (words.Count > 0)
        {
            var list = new VerticalStackLayout { Spacing = DesignTokens.Space8 };
            foreach (var word in words) list.Add(Styled($"{word.Word}: {word.Meaning}", "VfBody"));
            OutlinedButton save = null!;
            save = new OutlinedButton
            {
                Text = AppStrings.LuuVaoThe, Tone = ComponentTone.Accent,
                Command = Safely.Command(async () =>
                {
                    save.IsEnabled = false;
                    int saved = 0;
                    foreach (var word in words) if (await _stories.SaveWordAsync(word, SentenceWith(shown.Story, word.Word))) saved++;
                    Toast(string.Format(AppStrings.DaLuuTuFormat, saved));
                    SyncSoon();
                })
            };
            list.Add(save);
            views.Add(new SectionHeader { Title = AppStrings.TuMoiTrongTruyen });
            views.Add(new SurfaceCard { Content = list });
        }

        views.Add(new PrimaryButton { Text = AppStrings.VeKhoTruyen, Command = new Command(() => Go("..")) });
        Show([.. views]);
    }

    private static string SentenceWith(GrowingStory story, string word)
    {
        var target = new HashSet<string> { word };
        return story.Paragraphs.SelectMany(p => p).FirstOrDefault(s => WordForms.Split(s.English).Any(w => WordForms.IsIn(target, w)))?.English ?? string.Empty;
    }
}
