using VinaFlash.Application.Characters;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Exercises;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Rewards;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class LessonPlayerPage : ContentPage, IKeyTarget
{
    private const string DragTokenKey = "WordToken";
    private readonly LessonPlayerViewModel _viewModel;
    private WordTokenItem? _activeDraggedToken;

    private readonly ComboLayer _combo = new();
    private LessonResultView? _result;

    public LessonPlayerPage(LessonPlayerViewModel viewModel)
    {
        InitializeComponent();
        BlankBox.Stage = Root;
        BindingContext = _viewModel = viewModel;
        SpeakingWaveformView.Drawable = _viewModel.SpeakingWaveform;
        _viewModel.RequestSpeakingWaveformInvalidate += () => SpeakingWaveformView.Invalidate();
        _viewModel.AnswerChecked += OnAnswerChecked;
        _viewModel.ExerciseLoaded += OnExerciseLoaded;
        _viewModel.LeaveExercise = LeaveExerciseAsync;
        // Khung kết quả bật lên làm khung nhìn thấp đi: giữ nguyên chiều cao để đáp án không giật chỗ
        Scroller.SizeChanged += (_, _) =>
        {
            if (!_viewModel.IsChecked) Exercise.MinimumHeightRequest = Math.Max(0, Scroller.Height);
        };
        _viewModel.LessonFinished += OnLessonFinished;
        Root.Add(_combo);
        Grid.SetRowSpan(_combo, 3);
#if VF_APPLE
        Platforms.Apple.EdgeBack.Guard(this);
        // Ô nhập của iPhone và Mac giữ phím Enter cho riêng mình
        AnswerEntry.Completed += (_, _) => OnKey(LessonKey.Enter, true);
        BlankBox.Submitted += () => OnKey(LessonKey.Enter, true);
#endif
    }

    /// <summary>Phím tắt trong bài. Lệnh nào cũng là lệnh của nút có sẵn trên trang.</summary>
    public bool OnKey(LessonKey key, bool typing)
    {
        var now = new LessonMoment(typing, _result is not null, _viewModel.IsChecked, _viewModel.ShowCheckButton && _viewModel.CanCheck,
            _viewModel.HasAudio, _viewModel.IsChoiceMode ? _viewModel.ChoiceItems.Count : 0);
        var (action, choice) = LessonKeys.Resolve(key, now);
        if (_result is { } result && action == LessonAction.Next)
        {
            result.Back();
            return true;
        }

        System.Windows.Input.ICommand? command = action switch
        {
            LessonAction.Pick => _viewModel.SelectChoiceCommand,
            LessonAction.Check => _viewModel.CheckAnswerCommand,
            LessonAction.Next => _viewModel.NextExerciseCommand,
            LessonAction.Replay => _viewModel.PlayAudioCommand,
            LessonAction.Leave => _viewModel.ExitLessonCommand,
            _ => null
        };
        object? parameter = action == LessonAction.Pick ? _viewModel.ChoiceItems[choice] : null;
        if (command?.CanExecute(parameter) != true) return false;
        command.Execute(parameter);
        return true;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.CleanupSpeakingSession();
        // Hộp thoại hay rương phủ lên thì trang vẫn còn trong ngăn xếp; chỉ khi rời hẳn mới cho hàng đợi thưởng chạy tiếp
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(400), () =>
        {
            if (Shell.Current?.Navigation.NavigationStack.Contains(this) != true) _ = _viewModel.ReleaseRewardsAsync();
        });
    }

    protected override bool OnBackButtonPressed()
    {
        if (_result is not null) _result.Back();
        else _viewModel.ExitLessonCommand.Execute(null);
        return true;
    }

    private bool _entered;
    private bool _redoTold;

    /// <summary>Câu cũ lùi sang trái trước, câu mới theo sau: hai nhịp rời nhau nên mắt không phải đuổi theo.</summary>
    private Task LeaveExerciseAsync()
    {
        Feedback.Hide();
        return Motion.SlideOut(Exercise);
    }

    /// <summary>Câu mới trượt vào từ phải; câu đầu tiên hiện sẵn vì cả trang vừa chuyển cảnh.</summary>
    private void OnExerciseLoaded()
    {
        Feedback.Hide();
        if (_entered) Dispatcher.Dispatch(() =>
        {
            _ = Scroller.ScrollToAsync(0, 0, false);
            _ = Motion.SlideIn(Exercise, 64, MotionTokens.QuestionIn);
        });
        _entered = true;
        AnswerEntry.TypeEnglish(!_viewModel.IsAnswerVietnamese);
        Safely.Run(() => Keyboarding.StartTypingAsync(this));
        Talker.Rest(CastMood.Idle);
        if (!_viewModel.IsRedo || _redoTold) return;
        _redoTold = true;
        var services = IPlatformApplication.Current!.Services;
        services.GetRequiredService<ISoundEffectService>().Play(SoundEffect.Redo);
        services.GetRequiredService<Services.IVfOverlayService>().Toast($"{AppStrings.CungLamLaiCauSai}. {AppStrings.CungLamLaiCauSaiMoTa}", ToastTone.Info);
    }

    // ---------------------------------------------------------------- Chấm một câu

    private void OnAnswerChecked(AnswerReport report) => Safely.Run(() => OnAnswerCheckedAsync(report));

    private async Task OnAnswerCheckedAsync(AnswerReport report)
    {
        SemanticScreenReader.Default.Announce($"{report.Title}. {report.Message}");
        Feedback.AskWhy = Services.Plans.PlanStore.MayAskAi && _viewModel.AskableAnswer is { } asked ? () => AskFlashySheet.ShowAsync(asked.Exercise, asked.Answer) : null;
        _ = Feedback.ShowAsync(report);
        LessonProgress.Tone = report.Combo.IsHot ? ComponentTone.Warning : ComponentTone.Success;
        _ = _combo.ShowAsync(report.Combo);
        if (Talker.IsVisible) _ = Talker.ReactAsync(report.Outcome == AnswerOutcome.Wrong ? CastMood.Sad : CastMood.Happy);

        if (report.Outcome == AnswerOutcome.Wrong)
        {
            // Trắc nghiệm và ghép cặp tự lắc từng ô
            if (_viewModel.IsTextInputMode) _ = Motion.Shake(AnswerBox);
            if (_viewModel.IsBlankMode) _ = BlankBox.ShakeAsync();
            if (_viewModel.IsWordOrderMode) _ = Motion.Shake(AnswerFlexLayout);
            if (_viewModel.IsHeartsEnabled) await CrackHeartAsync();
            return;
        }

        if (report.Outcome == AnswerOutcome.Correct)
        {
            if (_viewModel.IsWordOrderMode) CelebrateWords();
            if (_viewModel.IsBlankMode) _ = BlankBox.CelebrateAsync();
            if (_viewModel.IsTextInputMode) _ = Motion.Hop(AnswerBox, 10);
        }

        await Motion.Delay(150);
        await LessonProgress.ShineAsync();
    }

    /// <summary>Làn sóng chạy dọc câu vừa ghép: từng ô nhảy lên, đổi xanh, sao lóe ở đầu và cuối câu.</summary>
    private void CelebrateWords()
    {
        var tiles = AnswerFlexLayout.Children.OfType<WordTile>().ToList();
        for (int i = 0; i < tiles.Count; i++) _ = tiles[i].CelebrateAsync(HopWave.DelayOf(i, tiles.Count));
        if (tiles.Count == 0 || AnswerFlexLayout.Parent is not Grid { Width: > 0, Height: > 0 } line) return;

        // Sao bám theo ô đầu và ô cuối, vì câu ngắn không chạy hết bề ngang
        Twinkle.Spot At(WordTile tile, double x, double y, double size, double delay) =>
            new((AnswerFlexLayout.X + tile.X + tile.Width * x) / line.Width, (AnswerFlexLayout.Y + tile.Y + tile.Height * y) / line.Height, size, delay);
        _ = Twinkle.PlayAsync(line, At(tiles[0], 0.06, 0.08, 18, 60), At(tiles[tiles.Count / 2], 0.9, 0.05, 14, 260), At(tiles[^1], 0.96, 0.85, 16, 420));
    }

    private async Task CrackHeartAsync()
    {
        _ = Motion.Shake(HeartsChip, 3);
        await Motion.Fade(HeartCrack, 1);
        await Motion.Delay(MotionTokens.Emphasis);
        await Motion.Fade(HeartCrack, 0);
    }

    // ---------------------------------------------------------------- Kết quả

    private void OnLessonFinished(SummaryScreen provisional, Task<LessonResultPlan> plan)
    {
        _result = new LessonResultView(_viewModel.LessonTitle, _viewModel.HasVocabulary ? new VocabularyCard(_viewModel) : null,
            () => _viewModel.ExitLessonCommand.ExecuteAsync(null));
        Root.Add(_result);
        Grid.SetRowSpan(_result, 3);
        _ = _result.RunAsync(provisional, plan);
    }

    // ---------------------------------------------------------------- Sắp xếp từ

    private void OnBankWordTapped(object? sender, EventArgs e)
    {
        if (sender is not VisualElement element) return;
        if (element.BindingContext is not WordTokenItem token) return;

        if (_viewModel.IsChecked || token.IsSelected) return;
        _ = WordFlight.PlayAsync(Root, element, token.Word, () => _viewModel.ToggleWordTokenCommand.Execute(token),
            () => AnswerFlexLayout.Children.OfType<VisualElement>().FirstOrDefault(v => v.BindingContext == token));
    }

    private void OnSelectedWordTapped(object? sender, EventArgs e)
    {
        if (sender is not VisualElement element) return;
        if (element.BindingContext is not WordTokenItem token) return;

        if (_viewModel.IsChecked) return;
        _ = WordFlight.PlayAsync(Root, element, token.Word, () => _viewModel.RemoveWordTokenCommand.Execute(token),
            () => WordBankLayout.Children.OfType<VisualElement>().FirstOrDefault(v => v.BindingContext == token));
    }

    private void OnSelectedWordDragStarting(object? sender, DragStartingEventArgs e)
    {
        var token = (sender as Element)?.Parent?.BindingContext as WordTokenItem
                    ?? (sender as BindableObject)?.BindingContext as WordTokenItem;
        if (token is null) return;

        _activeDraggedToken = token;
        e.Data.Properties[DragTokenKey] = token;
        e.Data.Text = token.Word;

        // Từ được nhấc lên: phóng nhẹ một nhịp rồi mờ đi, chừa lại chỗ trống
        if (sender is not Element { Parent: VisualElement word }) return;
        _lifted = word;
        _ = Motion.Pulse(word, 1.05);
        _ = Motion.Fade(word, 0.35);
    }

    private VisualElement? _lifted;
    private VisualElement? _aside;

    private void OnWordDragEnded(object? sender, DropCompletedEventArgs e)
    {
        StepBack();
        if (_lifted is not { } word) return;
        _lifted = null;
        _ = Motion.Fade(word, 1);
    }

    /// <summary>Từ đang bị kéo qua thì dạt sang bên, cho thấy chỗ sẽ chèn vào.</summary>
    private void OnWordDragOverWord(object? sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy;
        if (sender is not Element { Parent: VisualElement word } || word == _aside || word == _lifted) return;
        StepBack();
        _aside = word;
        _ = Motion.Value(word, "aside", 0, 10, MotionTokens.Quick, x => word.TranslationX = x);
    }

    private void OnWordDragLeave(object? sender, DragEventArgs e) => StepBack();

    private void StepBack()
    {
        if (_aside is not { } word) return;
        _aside = null;
        _ = Motion.Value(word, "aside", word.TranslationX, 0, MotionTokens.Quick, x => word.TranslationX = x);
    }

    private void OnWordDragOver(object? sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy;
    }

    private void OnSelectedWordDropped(object? sender, DropEventArgs e)
    {
        e.Handled = true;
        var target = (sender as Element)?.Parent?.BindingContext as WordTokenItem
                     ?? (sender as BindableObject)?.BindingContext as WordTokenItem;

        var dragged = ResolveDraggedToken(e);
        _activeDraggedToken = null;
        if (dragged is null || target is null) return;

        _viewModel.ReorderWordToken(dragged, target);
    }

    private void OnAnswerAreaDropped(object? sender, DropEventArgs e)
    {
        var dragged = ResolveDraggedToken(e);
        _activeDraggedToken = null;
        if (dragged is null) return;

        var pos = e.GetPosition(AnswerFlexLayout);
        if (pos is null || AnswerFlexLayout.Children.Count == 0)
        {
            _viewModel.MoveWordTokenToIndex(dragged, _viewModel.SelectedWordTokens.Count - 1);
            return;
        }

        // Tìm vị trí chèn chính xác theo tọa độ điểm thả (kể cả khi thả vào khoảng trống giữa các từ)
        int targetIndex = _viewModel.SelectedWordTokens.Count - 1;
        double minDist = double.MaxValue;
        for (int i = 0; i < AnswerFlexLayout.Children.Count; i++)
        {
            if (AnswerFlexLayout.Children[i] is not VisualElement child) continue;
            var cx = child.Bounds.Center.X;
            var cy = child.Bounds.Center.Y;
            var dx = pos.Value.X - cx;
            var dy = (pos.Value.Y - cy) * 2.5;
            var dist = dx * dx + dy * dy;
            if (dist < minDist)
            {
                minDist = dist;
                targetIndex = i;
            }
        }

        _viewModel.MoveWordTokenToIndex(dragged, targetIndex);
    }

    private void OnWordBankDropped(object? sender, DropEventArgs e)
    {
        e.Handled = true;
        var dragged = ResolveDraggedToken(e);
        _activeDraggedToken = null;
        if (dragged is null) return;

        _viewModel.RemoveWordTokenCommand.Execute(dragged);
    }

    private WordTokenItem? ResolveDraggedToken(DropEventArgs e)
    {
        if (e.Data.Properties.TryGetValue(DragTokenKey, out var value) && value is WordTokenItem token)
        {
            return token;
        }

        return _activeDraggedToken;
    }
}
