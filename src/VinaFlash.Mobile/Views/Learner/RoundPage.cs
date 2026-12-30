using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Learner;

namespace VinaFlash.Mobile.Views;

/// <summary>Khung của mọi lượt luyện ngắn: thanh tiến độ, chỗ đặt câu hỏi, bảng phản hồi, tiếng và rung. Trang con chỉ lo nội dung.</summary>
public abstract class RoundPage : VfPage
{
    protected readonly ITextToSpeechService Speech = Service<ITextToSpeechService>();
    protected readonly ISoundEffectService Sound = Service<ISoundEffectService>();
    protected readonly IHapticFeedbackService Haptic = Service<IHapticFeedbackService>();

    private readonly VfProgressBar _bar = new() { Margin = new Thickness(0, DesignTokens.Space12, 0, 0), IsVisible = false };
    private readonly FeedbackPanel _feedback = new();
    private readonly PhraseWheel _praise = PhraseWheel.Parse(AppStrings.LoiKhenNghe);
    private readonly PhraseWheel _comfort = PhraseWheel.Parse(AppStrings.LoiDongVien);
    private Action? _next;

    protected RoundPage(string title) : base(title, back: true)
    {
        Sound.Preload();
        if (OperatingSystem.IsAndroid()) Speech.Prepare();
        Stage = new VerticalStackLayout { Spacing = DesignTokens.Space16 };
        Body.Add(_bar);
        Body.Add(Stage);
        _feedback.Command = new Command(() =>
        {
            if (_next is not { } next) return;
            _next = null;
            _feedback.Hide();
            next();
        });
        var root = (Grid)Content;
        root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        root.Add(_feedback, 0, 2);
    }

    /// <summary>Chỗ đặt câu hỏi, thay ruột ở mỗi bước.</summary>
    protected VerticalStackLayout Stage { get; }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        Speech.Stop();
    }

    protected void Show(params View[] views)
    {
        Stage.Clear();
        foreach (var view in views) Stage.Add(view);
        _ = Motion.SlideIn(Stage);
    }

    /// <summary>Đã làm xong bao nhiêu phần; âm thì giấu thanh.</summary>
    protected void Progress(int done, int total)
    {
        _bar.IsVisible = total > 0;
        if (total > 0) _bar.Progress = (double)done / total;
    }

    /// <summary>Báo đúng sai ở đáy trang, bấm tiếp tục mới chạy <paramref name="next"/>.</summary>
    protected Task VerdictAsync(bool right, string message, string explanation, Action next)
    {
        _next = next;
        Ring(right);
        string title = right ? _praise.Next() : _comfort.Next();
        SemanticScreenReader.Default.Announce(title);
        return _feedback.ShowAsync(new AnswerReport(right ? AnswerOutcome.Correct : AnswerOutcome.Wrong, new ComboStep(0, ComboMoment.None, SoundEffect.Correct, false), title, message, explanation));
    }

    protected void Ring(bool right)
    {
        Sound.Play(right ? SoundEffect.Correct : SoundEffect.Wrong);
        Haptic.Play(right ? HapticEffect.Success : HapticEffect.Error);
    }

    /// <summary>Danh sách lựa chọn chấm ngay khi chạm. Chỉ nhận lần chạm đầu.</summary>
    protected static View Choices(IReadOnlyList<string> options, int answer, Func<bool, Task> chosen)
    {
        var stack = new VerticalStackLayout { Spacing = DesignTokens.Space12 };
        bool done = false;
        for (int i = 0; i < options.Count; i++)
        {
            int picked = i;
            stack.Add(new AnswerOption
            {
                LeadingBadge = (i + 1).ToString(), Text = options[i],
                Command = Safely.Command(async () =>
                {
                    if (done) return;
                    done = true;
                    var all = stack.Children.OfType<AnswerOption>().ToList();
                    all[picked].State = AnswerOptionState.Selected;
                    await Task.Delay(90);
                    all[answer].State = AnswerOptionState.Correct;
                    if (picked != answer) all[picked].State = AnswerOptionState.Wrong;
                    await chosen(picked == answer);
                })
            });
        }

        return stack;
    }

    protected static Label Centered(string text, string style)
    {
        var label = Styled(text, style);
        label.HorizontalTextAlignment = TextAlignment.Center;
        return label;
    }

    /// <summary>Nút loa nhỏ đọc một câu tiếng Anh.</summary>
    /// <param name="secret">Câu đang được hỏi bằng tai: trình đọc màn hình không được đọc ra đáp án.</param>
    protected View SpeakButton(string text, VinaFlash.Application.Characters.CastMember? who = null, bool secret = false) => new VfIconButton
    {
        IconSource = VfIcons.Speaker, Description = secret ? AppStrings.NgheLai : string.Format(AppStrings.NgheCauFormat, text), HorizontalOptions = LayoutOptions.Center,
        Command = Safely.Command(() => who is null ? Speech.SpeakAsync(text) : Speech.SpeakAsAsync(text, who))
    };

    protected static bool IsOpen(string feature) => Service<LearnerGate>().IsOn(feature);

    protected static void SyncSoon() => Service<IAutoSyncCoordinator>().ScheduleSync();

    /// <summary>Tính năng bị tắt từ xa khi trang vẫn mở được từ lối cũ: nói rõ rồi cho quay lại, không để trang trống.</summary>
    protected bool ShowClosed(string feature)
    {
        if (IsOpen(feature)) return false;
        Show(new EmptyState { Title = AppStrings.PhanNayDangNghi, Description = AppStrings.PhanNayDangNghiMoTa, ActionText = AppStrings.Back, ActionCommand = new Command(() => Go("..")) });
        return true;
    }
}
