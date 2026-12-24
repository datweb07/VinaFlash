using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>
/// Chuỗi kết quả sau bài học, phủ kín trang. Chạm lần đầu nhảy tới khung cuối, nút đi tiếp chỉ hiện khi đã diễn xong.
/// </summary>
public sealed class LessonResultView : Grid, IResultStage
{
    private readonly LessonResultSequence _sequence;
    private readonly ContentView _slot = new();
    private readonly PrimaryButton _continue;
    private readonly string _lessonTitle;
    private readonly View? _summaryExtra;
    private readonly Func<Task> _leave;
    private Task _plan = Task.CompletedTask;
    private ResultSlide? _slide;

    public LessonResultView(string lessonTitle, View? summaryExtra, Func<Task> leave)
    {
        _lessonTitle = lessonTitle;
        _summaryExtra = summaryExtra;
        _leave = leave;
        _sequence = new LessonResultSequence(this);
        BackgroundColor = ThemeTokenHelper.Themed("Canvas");
        RowDefinitions = [new(GridLength.Star), new(GridLength.Auto)];
        _continue = new PrimaryButton
        {
            Text = AppStrings.Continue,
            Margin = new Thickness(DesignTokens.Space16, DesignTokens.Space8, DesignTokens.Space16, DesignTokens.Space16),
            Command = new Command(async () => await _sequence.ContinueAsync())
        };
        HideButton();
        this.Add(_slot);
        this.Add(_continue, 0, 1);
        SkipOnTap(this);
    }

    public async Task RunAsync(SummaryScreen provisional, Task<LessonResultPlan> plan)
    {
        _plan = plan;
        await _sequence.StartAsync(provisional, plan);
    }

    /// <summary>Phím quay lại: như chạm một lần nữa, không bỏ qua phần thưởng nào.</summary>
    public void Back()
    {
        if (_sequence.Phase == ResultPhase.Playing) _sequence.Skip();
        else _ = _sequence.ContinueAsync();
    }

    async Task IResultStage.PlayAsync(ResultScreen screen, CancellationToken skip)
    {
        HideButton();
        _slide = screen switch
        {
            SummaryScreen summary => new SummarySlide(summary, _lessonTitle, _summaryExtra),
            StreakScreen streak => new StreakSlide(streak),
            QuestScreen quests => new QuestSlide(quests),
            HonorScreen honor => new HonorSlide(honor),
            _ => throw new ArgumentOutOfRangeException(nameof(screen))
        };
        _slot.Content = _slide;
        SkipOnTap(_slide);
        for (int i = 0; i < 20 && !_slide.IsLoaded; i++) await Task.Delay(10);
        SemanticScreenReader.Default.Announce(_slide.Spoken);
        await _slide.PlayAsync(skip);
        // Hoạt họa đã xong mà máy chủ chưa trả lời: cho thấy app đang chờ, không để màn hình đứng im
        if (screen is SummaryScreen && !_plan.IsCompleted) ShowButton(waiting: true);
    }

    Task IResultStage.RefineAsync(SummaryScreen summary, CancellationToken skip) =>
        _slide is SummarySlide slide ? slide.RefineAsync(summary, skip) : Task.CompletedTask;

    void IResultStage.Settle(ResultScreen screen, bool isLast)
    {
        _slide?.Settle();
        _continue.Text = isLast ? AppStrings.XongViec : AppStrings.Continue;
        ShowButton(waiting: false);
    }

    Task IResultStage.LeaveAsync() => _leave();

    private void HideButton()
    {
        Motion.Stop(_continue, "pop", settle: false); // bấm khi nút còn đang bật ra
        _continue.Scale = 1;
        _continue.Opacity = 0;
        _continue.InputTransparent = true;
        _continue.IsLoading = false;
    }

    private void ShowButton(bool waiting)
    {
        bool hidden = _continue.Opacity < 1;
        _continue.IsLoading = waiting;
        _continue.InputTransparent = false;
        if (hidden) _ = Motion.PopIn(_continue, 0.9);
    }

    private void SkipOnTap(View view)
    {
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => _sequence.Skip();
        view.GestureRecognizers.Add(tap);
    }
}
