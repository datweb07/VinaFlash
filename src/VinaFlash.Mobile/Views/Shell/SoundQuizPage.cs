using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Practice;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Views;

/// <summary>Luyện tai: nghe một từ rồi chọn giữa hai từ dễ lẫn. Chọn là chấm ngay, không có nút kiểm tra.</summary>
public sealed class SoundQuizPage : VfPage
{
    private readonly ITextToSpeechService _speech = Service<ITextToSpeechService>();
    private readonly ISoundEffectService _sound = Service<ISoundEffectService>();
    private readonly IHapticFeedbackService _haptic = Service<IHapticFeedbackService>();

    // Chừa chỗ phía trên cho dòng đếm câu liền
    private readonly VfProgressBar _bar = new() { Margin = new Thickness(0, DesignTokens.Space12, 0, 0) };
    private readonly RoundButton _speaker = new() { Size = 104, Icon = VfIcons.SpeakerOnColor, Description = AppStrings.NgheLaiCau };
    private readonly RoundButton _slow = new() { Size = 64, IsQuiet = true, Icon = VfIcons.SpeakerSlow, Description = AppStrings.NgheCham };
    private readonly VerticalStackLayout _options = new() { Spacing = DesignTokens.Space12 };
    private readonly VerticalStackLayout _question;
    private readonly FeedbackPanel _feedback = new();
    private readonly ComboLayer _comboLayer = new();
    private readonly AnswerComboTracker _combo = new();
    private readonly PhraseWheel _praise = PhraseWheel.Parse(AppStrings.LoiKhenNghe);
    private readonly PhraseWheel _comfort = PhraseWheel.Parse(AppStrings.LoiDongVien);
    private readonly SoundProgress _progress = SoundsPage.LoadProgress();

    private IReadOnlyList<SoundQuestion> _round = [];
    private int _index;
    private int _right;
    private bool _checked;

    public SoundQuizPage() : base(AppStrings.LuyenTai, back: true)
    {
        _sound.Preload();
        _speaker.Command = new Command(() => _ = _speech.SpeakAsync(Current.Spoken));
        _slow.Command = new Command(() => _ = _speech.SpeakSlowlyAsync(Current.Spoken));
        _feedback.Command = new Command(Next);

        var prompt = Styled(AppStrings.BanNgheThayTuNao, "VfTitle");
        prompt.HorizontalTextAlignment = TextAlignment.Center;
        var speakers = new HorizontalStackLayout { Spacing = DesignTokens.Space20, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, DesignTokens.Space24), Children = { _speaker, _slow } };
        _question = new VerticalStackLayout { Spacing = DesignTokens.Space12, Children = { prompt, speakers, _options } };
        Body.Add(_bar);
        Body.Add(_question);

        var root = (Grid)Content;
        root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        root.Add(_feedback, 0, 2);
        root.Add(_comboLayer, 0, 1);
        Start();
    }

    private SoundQuestion Current => _round[_index];

    protected override void OnAppearing()
    {
        base.OnAppearing();
        // Đọc ngay khi trang vừa đứng yên, để câu đầu không bị tiếng chuyển trang lấn
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(450), () => { if (!_checked) _speaker.Command?.Execute(null); });
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _speech.Stop();
    }

    private void Start()
    {
        _round = SoundQuiz.Build(_progress, Random.Shared);
        (_index, _right) = (0, 0);
        _combo.Reset();
        _bar.Progress = 0;
        Show();
    }

    private void Show()
    {
        _checked = false;
        _feedback.Hide();
        _speaker.SpokenText = _slow.SpokenText = Current.Spoken;
        _options.Clear();
        for (int i = 0; i < Current.Options.Count; i++)
        {
            int picked = i;
            _options.Add(new AnswerOption { LeadingBadge = (i + 1).ToString(), Text = Current.Options[i], Command = Safely.Command(() => CheckAsync(picked)) });
        }
    }

    private async Task CheckAsync(int picked)
    {
        if (_checked) return;
        _checked = true;
        _speech.Stop();
        var options = _options.Children.OfType<AnswerOption>().ToList();
        options[picked].State = AnswerOptionState.Selected;
        // Bộ đọc cần một nhịp để im hẳn, nếu không tiếng đúng sai bị giữ im lặng theo
        await Task.Delay(90);

        bool correct = picked == Current.Answer;
        options[Current.Answer].State = AnswerOptionState.Correct;
        if (!correct) options[picked].State = AnswerOptionState.Wrong;
        if (correct) _right++;
        _progress.Record(Current.Sound, correct);
        SoundsPage.SaveProgress(_progress);

        var step = _combo.Record(correct ? AnswerOutcome.Correct : AnswerOutcome.Wrong);
        _sound.Play(step.Sound);
        _haptic.Play(correct ? HapticEffect.Success : HapticEffect.Error);
        _bar.Tone = step.IsHot ? ComponentTone.Warning : ComponentTone.Success;
        _bar.Progress = (double)(_index + 1) / _round.Count;
        string title = correct ? _praise.Next() : _comfort.Next();
        SemanticScreenReader.Default.Announce(title);
        _ = _comboLayer.ShowAsync(step);
        await _feedback.ShowAsync(new AnswerReport(correct ? AnswerOutcome.Correct : AnswerOutcome.Wrong, step, title,
            correct ? string.Empty : string.Format(AppStrings.DapAnFormat, Current.Spoken), correct ? string.Empty : $"/{Current.Sound.Symbol}/ {Current.Sound.Tip}"));
    }

    private void Next()
    {
        if (!_checked) return;
        if (_index + 1 >= _round.Count)
        {
            Finish();
            return;
        }

        _index++;
        Show();
        _ = Motion.SlideIn(_question);
        _speaker.Command?.Execute(null);
    }

    private void Finish()
    {
        _feedback.Hide();
        _sound.Play(SoundEffect.AllDone);
        _ = Services.Energy.GuestPractice.RewardAsync();
        _haptic.Play(HapticEffect.Milestone);
        var flashy = new FlashyView(150, FlashyMood.Cheer) { HorizontalOptions = LayoutOptions.Center };
        var title = Styled(AppStrings.XongLuotLuyenTai, "VfDisplay");
        var detail = Styled(string.Format(AppStrings.NgheDungFormat, _right, _round.Count), "VfBody");
        title.HorizontalTextAlignment = detail.HorizontalTextAlignment = TextAlignment.Center;
        VerticalStackLayout summary = null!;
        summary = new VerticalStackLayout
        {
            Spacing = DesignTokens.Space16, Margin = new Thickness(0, DesignTokens.Space32),
            Children =
            {
                flashy, title, detail,
                new PrimaryButton { Text = AppStrings.LuyenThemLuot, IsShiny = true, Tone = ComponentTone.Accent, Command = new Command(Again) },
                new OutlinedButton { Text = AppStrings.VeBangAm, Command = new Command(() => Go("..")) }
            }
        };
        _question.IsVisible = false;
        Body.Add(summary);
        _ = Motion.PopIn(title);

        void Again()
        {
            Body.Remove(summary);
            _question.IsVisible = true;
            _ = _comboLayer.ShowAsync(new ComboStep(0, ComboMoment.None, SoundEffect.TapSoft, false));
            Start();
            _speaker.Command?.Execute(null);
        }
    }
}
