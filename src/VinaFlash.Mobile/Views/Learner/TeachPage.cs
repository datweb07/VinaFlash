using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using VinaFlash.Application.Characters;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Teach;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Dạy Nghé: Nghé viết câu, người học tìm chỗ sai, chọn cách sửa rồi giảng cho Nghé hiểu.</summary>
public sealed class TeachPage : RoundPage
{
    private const double NgheHeight = 132;

    private readonly TeachService _teach = Service<TeachService>();
    private CastView _nghe = new(Cast.Nghe, NgheHeight);
    private IReadOnlyList<TeachTurn> _turns = [];
    private int _index, _right, _scored;
    private bool _exam, _clean, _loaded;

    public TeachPage() : base(AppStrings.DayNghe)
    {
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_loaded) return;
        _loaded = true;
        Safely.Run(WelcomeAsync);
    }

    private async Task WelcomeAsync()
    {
        if (ShowClosed(LearnerFeatures.Teach)) return;
        await Service<ILearnerStore>().CountAsync(LearnerFeatures.Teach);
        var alone = await _teach.CatchUpAsync();
        var exam = await _teach.ExamAsync();
        bool knows = (await _teach.DiaryAsync()).Count > 0;
        _nghe = new CastView(Cast.Nghe, 180);

        var views = new List<View>
        {
            Center(_nghe),
            Centered(knows ? AppStrings.NgheChoBanDay : AppStrings.NgheChaoLanDau, "VfTitle"),
            Centered(alone.Count > 0 ? AppStrings.NgheTuVietNhatKy : AppStrings.NgheDayMoTa, "VfBody"),
            new PrimaryButton { Text = AppStrings.BatDauDay, IsShiny = true, Command = Safely.Command(StartAsync) }
        };
        if (exam is not null) views.Add(new ListRow { IconSource = VfIcons.Exam, Title = AppStrings.NgheThiCuoiTuan, Command = new Command(() => StartExam(exam)) });
        if (knows) views.Add(Row(VfIcons.Diary, AppStrings.NhatKyCuaNghe, "nghe-diary"));
        Progress(0, 0);
        Show([.. views]);
        _ = _nghe.ReactAsync(CastMood.Happy);
    }

    private async Task StartAsync()
    {
        _exam = false;
        Begin(await _teach.PlanAsync());
    }

    private void StartExam(IReadOnlyList<MeaningTurn> turns)
    {
        _exam = true;
        Begin(turns);
    }

    private void Begin(IReadOnlyList<TeachTurn> turns)
    {
        (_turns, _index, _right, _scored) = (turns, 0, 0, 0);
        Turn();
    }

    private void Turn()
    {
        Progress(_index, _turns.Count);
        if (_index >= _turns.Count)
        {
            Safely.Run(_exam ? FinishExamAsync : FinishAsync);
            return;
        }

        _clean = true;
        _nghe = new CastView(Cast.Nghe, NgheHeight);
        switch (_turns[_index])
        {
            case MeaningTurn turn: AskMeaning(turn); break;
            case SentenceTurn turn: AskSpot(turn); break;
            case NaturalTurn turn: AskNatural(turn); break;
        }
    }

    private void Next()
    {
        _index++;
        Turn();
    }

    private Task CloseTurnAsync(bool right, string message, string explanation)
    {
        _scored++;
        if (right) _right++;
        _ = _nghe.ReactAsync(CastMood.Happy);
        return VerdictAsync(right, message, explanation, Next);
    }

    // ----- Nghé quên một từ -----

    private void AskMeaning(MeaningTurn turn)
    {
        _nghe.Rest(CastMood.Think);
        Show(Scene(Styled(turn.Word.Front, "VfTitle"), SpeakButton(turn.Word.Front, Cast.Nghe)),
            Styled(_exam ? AppStrings.NgheThiTuNayLaGi : AppStrings.NgheQuenTuNay, "VfHeading"),
            Choices(turn.Options, turn.Answer, async right =>
            {
                await _teach.AnswerWordAsync(turn.Word, right);
                await CloseTurnAsync(right, right ? string.Empty : $"{turn.Word.Front}: {turn.Word.Back}", turn.Word.Example ?? string.Empty);
            }));
        Safely.Run(() => Speech.SpeakAsAsync(turn.Word.Front, Cast.Nghe));
    }

    // ----- Nghé phân vân hai cách nói -----

    private void AskNatural(NaturalTurn turn)
    {
        _nghe.Rest(CastMood.Think);
        Show(Scene(Styled(turn.Pair.Situation, "VfHeading")), Styled(AppStrings.CauNaoTuNhienHon, "VfHeading"),
            Choices(turn.Options, turn.Answer, async right =>
            {
                Safely.Run(() => Speech.SpeakAsAsync(turn.Pair.Natural, Cast.Nghe));
                await CloseTurnAsync(right, turn.Pair.Natural, turn.Pair.Why);
            }));
    }

    // ----- Nghé viết một câu -----

    private void AskSpot(SentenceTurn turn)
    {
        var words = new FlexLayout { Wrap = FlexWrap.Wrap }; // canh giữa thì Android cắt mất cạnh trên của ô
        bool done = false;
        int misses = 0;
        for (int i = 0; i < turn.Words.Count; i++)
        {
            int at = i;
            View? tile = null;
            tile = VfComponent.Touchable(Word(turn.Words[i]), turn.Words[i], () => Safely.Run(() => TapAsync(at, tile!)));
            tile.Margin = new Thickness(0, 0, DesignTokens.Space8, DesignTokens.Space8);
            words.Add(tile);
        }

        Show(Scene(words, Styled(turn.Source.Meaning, "VfCaption")), Styled(AppStrings.CauNayCoSaiKhong, "VfHeading"), Styled(AppStrings.ChamVaoTuSai, "VfCaption"),
            new OutlinedButton { Text = AppStrings.CauDungRoi, Tone = ComponentTone.Accent, Command = Safely.Command(SayFineAsync) });

        async Task TapAsync(int at, View tile)
        {
            if (done) return;
            if (turn.IsFine)
            {
                done = true;
                await FineAsync(turn, false);
            }
            else if (turn.Spot.Contains(at))
            {
                done = true;
                Ring(true);
                await FoundAsync();
            }
            else
            {
                _clean = false;
                Haptic.Play(HapticEffect.Error);
                await Motion.Shake(tile);
                // Tìm hai lần chưa ra thì Nghé tự chỉ, không để người học dò từng từ
                if (++misses < 2 || done) return;
                done = true;
                await FoundAsync();
            }
        }

        async Task SayFineAsync()
        {
            if (done) return;
            done = true;
            if (turn.IsFine)
            {
                await FineAsync(turn, true);
                return;
            }

            _clean = false;
            Ring(false);
            await FoundAsync();
        }

        async Task FoundAsync()
        {
            foreach (int i in turn.Spot) ((Grid)words.Children[i]).Children[0] = Word(turn.Words[i], ComponentTone.Error);
            SemanticScreenReader.Default.Announce(string.Format(AppStrings.ChoSaiLaFormat, string.Join(' ', turn.Spot.Order().Select(i => turn.Words[i]))));
            await Task.Delay(700);
            AskFix(turn);
        }
    }

    private async Task FineAsync(SentenceTurn turn, bool right)
    {
        await _teach.AnswerSentenceAsync(turn.Source, right);
        Safely.Run(() => Speech.SpeakAsAsync(turn.Source.Right, Cast.Nghe));
        await CloseTurnAsync(right, right ? AppStrings.NgheVietDungRoi : AppStrings.CauNayVonDungRoi, turn.Source.Right);
    }

    private void AskFix(SentenceTurn turn)
    {
        var options = turn.Fixes.Select(f => f.Length == 0 ? AppStrings.BoHanChoNay : f).ToList();
        Show(Scene(Marked(turn), Styled(turn.Source.Meaning, "VfCaption")), Styled(AppStrings.SuaThanhGi, "VfHeading"),
            Choices(options, turn.FixAnswer, async right =>
            {
                _clean &= right;
                Ring(right);
                await Task.Delay(right ? 500 : 1100);
                AskReason(turn);
            }));
    }

    private void AskReason(SentenceTurn turn)
    {
        _nghe.Rest(CastMood.Listen);
        Show(Scene(Styled(turn.Source.Right, "VfHeading"), Styled(AppStrings.NgheHoiViSao, "VfCaption")), Styled(AppStrings.GiangChoNgheNhe, "VfHeading"),
            Choices(turn.Reasons.Select(r => r.Reason).ToList(), turn.ReasonAnswer, async right =>
            {
                _clean &= right;
                await _teach.AnswerSentenceAsync(turn.Source, _clean);
                await Task.Delay(right ? 300 : 900);
                Understood(turn);
            }));
    }

    /// <summary>Câu đúng luôn là thứ nhìn thấy sau cùng và to nhất.</summary>
    private void Understood(SentenceTurn turn)
    {
        _nghe.Rest(CastMood.Idle);
        Show(Scene(Styled(turn.Source.Right, "VfDisplay"), Styled(turn.Source.Meaning, "VfBody"), SpeakButton(turn.Source.Right, Cast.Nghe)),
            Styled(AppStrings.NgheThuCauKhac, "VfCaption"), Styled(turn.Source.Next, "VfHeading"));
        Safely.Run(() => Speech.SpeakAsAsync(turn.Source.Right, Cast.Nghe));
        Safely.Run(() => CloseTurnAsync(_clean, TeachContent.Rule(turn.Source.RuleId).Reason, string.Empty));
    }

    // ----- Hết lượt -----

    private async Task FinishAsync()
    {
        var summary = await _teach.FinishAsync(_right, _scored);
        SyncSoon();
        Celebrate();
        var lines = new VerticalStackLayout { Spacing = DesignTokens.Space12 };
        foreach (var line in summary.Diary.Lines) lines.Add(DiaryPageView.Line(line, Speech));
        _nghe = new CastView(Cast.Nghe, NgheHeight);
        Show(Center(_nghe), Centered(AppStrings.NgheCamOnBan, "VfTitle"), Centered(string.Format(AppStrings.DayDungFormat, summary.Taught, summary.Total), "VfBody"),
            new SectionHeader { Title = AppStrings.HomNayNgheViet }, new SurfaceCard { Content = lines },
            new PrimaryButton { Text = AppStrings.Xong, Command = new Command(() => Go("..")) },
            new OutlinedButton { Text = AppStrings.DayThemLuot, Tone = ComponentTone.Accent, Command = Safely.Command(StartAsync) },
            new OutlinedButton { Text = AppStrings.XemNhatKy, IsTextOnly = true, Command = new Command(() => Go("nghe-diary")) });
        _ = _nghe.ReactAsync(CastMood.Happy);
    }

    private async Task FinishExamAsync()
    {
        var result = await _teach.FinishExamAsync(_right, _scored);
        SyncSoon();
        Celebrate();
        _nghe = new CastView(Cast.Nghe, 180);
        Show(Center(_nghe), Centered(string.Format(AppStrings.NgheThiDuocFormat, result.Right, result.Total), "VfTitle"), Centered(AppStrings.NgheThiMoTa, "VfBody"),
            new PrimaryButton { Text = AppStrings.Xong, Command = new Command(() => Go("..")) });
        _ = _nghe.ReactAsync(CastMood.Happy);
    }

    private void Celebrate()
    {
        Sound.Play(SoundEffect.AllDone);
        Haptic.Play(HapticEffect.Milestone);
    }

    // ----- Hình -----

    private static View Center(View view)
    {
        view.HorizontalOptions = LayoutOptions.Center;
        return view;
    }

    /// <summary>Nghé đứng cạnh khung lời của mình.</summary>
    private Grid Scene(params View[] says)
    {
        (_nghe.Parent as Layout)?.Remove(_nghe);
        var talk = new VerticalStackLayout { Spacing = DesignTokens.Space8 };
        foreach (var view in says) talk.Add(view);
        var grid = new Grid { ColumnSpacing = DesignTokens.Space12, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], Margin = new Thickness(0, DesignTokens.Space12, 0, 0) };
        _nghe.VerticalOptions = LayoutOptions.End;
        grid.Add(_nghe);
        grid.Add(new SurfaceCard { VerticalOptions = LayoutOptions.Center, Content = talk }, 1);
        return grid;
    }

    private static Border Word(string text, ComponentTone tone = ComponentTone.Neutral)
    {
        var (soft, strong, border) = ThemeTokenHelper.GetTonePalette(tone);
        var label = new Label { Text = text, FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontHeading, VerticalOptions = LayoutOptions.Center, TextColor = tone == ComponentTone.Neutral ? ThemeTokenHelper.Themed("TextPrimary") : strong };
        return new Border
        {
            Content = label, Padding = new Thickness(DesignTokens.Space8, 0), MinimumHeightRequest = 48, MinimumWidthRequest = 40, StrokeThickness = DesignTokens.SizeBorder,
            BackgroundColor = tone == ComponentTone.Neutral ? ThemeTokenHelper.Themed("SurfaceElevated") : soft,
            Stroke = new SolidColorBrush(tone == ComponentTone.Neutral ? ThemeTokenHelper.Themed("Border") : border), StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusSmall }
        };
    }

    /// <summary>Câu của Nghé với chỗ sai gạch ngang.</summary>
    private static Label Marked(SentenceTurn turn)
    {
        var text = new FormattedString();
        for (int i = 0; i < turn.Words.Count; i++)
        {
            bool wrong = turn.Spot.Contains(i);
            text.Spans.Add(new Span { Text = turn.Words[i], TextDecorations = wrong ? TextDecorations.Strikethrough : TextDecorations.None, TextColor = ThemeTokenHelper.Themed(wrong ? "Error" : "TextPrimary") });
            text.Spans.Add(new Span { Text = " " });
        }

        var label = Styled(string.Empty, "VfHeading");
        label.FormattedText = text;
        return label;
    }
}
