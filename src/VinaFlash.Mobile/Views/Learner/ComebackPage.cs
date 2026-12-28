using VinaFlash.Application.Effects;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Comeback;
using VinaFlash.Application.Learner.Teach;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Mở lại app sau một thời gian: Nghé kể chuyện, mười câu nhanh, rồi biết mình vẫn nhớ bao nhiêu. Không nhắc tới ngày đã nghỉ.</summary>
public sealed class ComebackPage : RoundPage
{
    private readonly ComebackService _service = Service<ComebackService>();
    private readonly List<LearnerWord> _forgotten = [];

    public ComebackPage() : base(AppStrings.GapLaiBan) => Safely.Run(OpenAsync);

    private async Task OpenAsync()
    {
        if (ShowClosed(LearnerFeatures.Comeback)) return;
        var questions = await _service.QuestionsAsync();
        int moved = await _service.OpenAsync();
        var diary = Service<Services.Learner.LearnerGate>().IsOn(LearnerFeatures.Teach) ? await Service<TeachService>().CatchUpAsync() : [];
        SyncSoon();
        if (questions.Count == 0)
        {
            Show(new EmptyState { Title = AppStrings.ChuaCoTuDeHoi, Description = AppStrings.ChuaCoTuDeHoiMoTa, ActionText = AppStrings.Back, ActionCommand = new Command(() => Go("..")) });
            return;
        }

        var views = new List<View> { new FlashyView(130, FlashyMood.Wave) { HorizontalOptions = LayoutOptions.Center }, Centered(AppStrings.VuiGapLai, "VfTitle"), Centered(string.Format(AppStrings.VuiGapLaiMoTaFormat, questions.Count), "VfBody") };
        if (diary.Count > 0)
        {
            var lines = new VerticalStackLayout { Spacing = DesignTokens.Space8, Children = { Styled(AppStrings.NgheVietChoBan, "VfHeading") } };
            foreach (var line in diary[^1].Lines)
            {
                lines.Add(Styled(line.En, "VfBody"));
                lines.Add(Styled(line.Vi, "VfCaption"));
            }

            views.Add(new SurfaceCard { Content = lines });
        }

        if (moved > 0) views.Add(Centered(string.Format(AppStrings.DaChiaLichOnFormat, ComebackPlan.PerDay), "VfCaption"));
        views.Add(new PrimaryButton { Text = AppStrings.BatDauOn, IsShiny = true, Command = new Command(() => Ask(questions, 0, 0)) });
        views.Add(new OutlinedButton { Text = AppStrings.DeSau, IsTextOnly = true, Command = new Command(() => Go("..")) });
        Show([.. views]);
    }

    private void Ask(IReadOnlyList<MeaningTurn> questions, int at, int right)
    {
        Progress(at, questions.Count);
        if (at == questions.Count)
        {
            Safely.Run(() => FinishAsync(right, questions.Count));
            return;
        }

        var turn = questions[at];
        Show(Styled(turn.Word.Front, "VfDisplay"), SpeakButton(turn.Word.Front), Choices(turn.Options, turn.Answer, async ok =>
        {
            await _service.AnswerAsync(turn, ok);
            if (!ok) _forgotten.Add(turn.Word);
            Safely.Run(() => Speech.SpeakAsync(turn.Word.Front));
            await VerdictAsync(ok, ok ? string.Empty : turn.Word.Back, turn.Word.Example ?? string.Empty, () => Ask(questions, at + 1, right + (ok ? 1 : 0)));
        }));
    }

    private async Task FinishAsync(int right, int total)
    {
        await _service.FinishAsync();
        SyncSoon();
        Sound.Play(SoundEffect.AllDone);
        Haptic.Play(HapticEffect.Milestone);
        var views = new List<View> { new FlashyView(130, FlashyMood.Cheer) { HorizontalOptions = LayoutOptions.Center }, Centered(string.Format(AppStrings.VanNhoFormat, right, total), "VfTitle") };
        if (_forgotten.Count > 0)
        {
            views.Add(new SectionHeader { Title = AppStrings.TuCanNhacLai });
            foreach (var word in _forgotten.Take(3)) views.Add(Styled($"{word.Front}: {word.Back}", "VfHeading"));
        }

        views.Add(new PrimaryButton { Text = AppStrings.HocTiep, Command = new Command(() => Go("..")) });
        Show([.. views]);
    }
}
