using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>
/// Lần đầu mở app (mục 4.3): chào → lý do → mục tiêu → trình độ → vào bài.
/// Sau bài đầu tiên (mode=after): mời tạo tài khoản → xin nhắc học.
/// </summary>
public sealed class OnboardingPage : ContentPage, IQueryAttributable
{
    private enum Step { Welcome, Reason, Goal, Level, Save, Reminder }

    private readonly IAppPreferencesService _preferences;
    private readonly ILocalLearningRepository _learning;
    private readonly ITokenStorageService _tokens;
    private readonly IDailyReminderService _reminder;
    private readonly VerticalStackLayout _body = new() { Spacing = DesignTokens.Space16 };
    private readonly FlashyView _flashy = new(170, canTap: true) { HorizontalOptions = LayoutOptions.Center };
    private readonly VfProgressBar _progress = new() { Margin = new Thickness(DesignTokens.Space24, DesignTokens.Space16) };
    private readonly List<View> _choices = [];
    private Step _step = Step.Welcome;

    public OnboardingPage(
        IAppPreferencesService preferences,
        ILocalLearningRepository learning,
        ITokenStorageService tokens,
        IDailyReminderService reminder)
    {
#if VF_APPLE
        Platforms.Apple.EdgeBack.Guard(this);
#endif
        _preferences = preferences;
        _learning = learning;
        _tokens = tokens;
        _reminder = reminder;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);
        var column = new VerticalStackLayout
        {
            Spacing = DesignTokens.Space16,
            // Trên cao hơn dưới: vùng cuộn cắt ở mép cột, Flashy nhảy lên không được mất chỏm tóc
            Padding = new Thickness(DesignTokens.Space24, DesignTokens.Space24 * 3, DesignTokens.Space24, DesignTokens.Space24),
            VerticalOptions = LayoutOptions.Center,
            Children = { _flashy, _body }
        };
        var root = new Grid { RowDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
        root.Add(_progress);
        root.Add(new ScrollView { Content = column }, 0, 1);
        Content = root;
        Show(Step.Welcome);
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("mode", out var mode) && mode?.ToString() == "after") Show(Step.Save);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(AppearAsync);
    }

    private async Task AppearAsync()
    {
        // Quay về từ trang đăng ký đã thành công thì sang bước nhắc học
        if (_step == Step.Save && !string.IsNullOrWhiteSpace(await _tokens.GetAccessTokenAsync())) Show(Step.Reminder);
    }

    protected override bool OnBackButtonPressed()
    {
        if (_step is Step.Reason or Step.Goal or Step.Level) Show(_step - 1);
        return true;
    }

    private void Show(Step step)
    {
        if (step == Step.Reminder && !ThisDevice.CanRemind)
        {
            // Máy không tự nhắc được thì đừng xin phép rồi im lặng
            Safely.Run(FinishAsync);
            return;
        }

        bool forward = step >= _step;
        _step = step;
        _body.Clear();
        _choices.Clear();
        // Bốn bước đầu mới cần biết còn bao xa; hai bước sau bài đầu tiên đứng riêng
        _progress.IsVisible = step <= Step.Level;
        // Mũi tên trên thanh tiêu đề của máy tính: chỉ có khi bấm vào là lùi được một bước
        Shell.SetBackButtonBehavior(this, new BackButtonBehavior { IsVisible = step is Step.Reason or Step.Goal or Step.Level });
        _progress.Progress = ((int)step + 1) / 4.0;

        switch (step)
        {
            case Step.Welcome:
                Heading(FlashyMood.Wave, AppStrings.WelcomeTitle, AppStrings.WelcomeBody);
                Primary(AppStrings.Start, () => Show(Step.Reason));
                break;

            case Step.Reason:
                Heading(FlashyMood.Think, AppStrings.ReasonTitle);
                foreach (var reason in new[] { AppStrings.ReasonWork, AppStrings.ReasonStudy, AppStrings.ReasonTravel, AppStrings.ReasonFun })
                {
                    Choice(reason, () => { _preferences.LearnReason = reason; Show(Step.Goal); });
                }

                break;

            case Step.Goal:
                Heading(FlashyMood.Cheer, AppStrings.GoalTitle);
                foreach (var goal in new[] { 10, 20, 30, 50 })
                {
                    Choice(string.Format(AppStrings.GoalXp, goal), async () =>
                    {
                        await _learning.UpdatePreferencesLocallyAsync(goal, "Asia/Ho_Chi_Minh");
                        Show(Step.Level);
                    });
                }

                break;

            case Step.Level:
                Heading(FlashyMood.Read, AppStrings.LevelTitle);
                Primary(AppStrings.LevelNew, async () => await StartLearningAsync(placement: false));
                Choice(AppStrings.LevelSome, async () => await StartLearningAsync(placement: true));
                break;

            case Step.Save:
                Heading(FlashyMood.Celebrate, AppStrings.SaveTitle, AppStrings.SaveBody);
                Primary(AppStrings.SignUp, () => _ = Shell.Current.GoToAsync("auth?mode=register"));
                Choice(AppStrings.Later, () => Show(Step.Reminder));
                break;

            case Step.Reminder:
                Heading(FlashyMood.Wave, AppStrings.ReminderTitle, AppStrings.ReminderBody);
                Primary(AppStrings.ReminderAllow, async () =>
                {
                    var (granted, _) = await _reminder.ConfigureDailyReminderAsync(true, _preferences.DailyReminderTime);
                    _preferences.DailyReminderEnabled = granted;
                    await FinishAsync();
                });
                Choice(AppStrings.Later, async () => await FinishAsync());
                break;
        }

        _ = Motion.SlideIn(_body, forward ? 48 : -48);
        _ = Motion.StaggerIn(_choices);
    }

    private async Task StartLearningAsync(bool placement)
    {
        _preferences.OnboardingCompleted = true;
        _preferences.PendingFirstLessonPrompt = true;

        var route = "placement";
        if (!placement)
        {
            var course = (await _learning.GetCoursesAsync()).FirstOrDefault();
            var detail = course is null ? null : await _learning.GetCourseDetailAsync(course.Id);
            var lesson = detail?.Units.SelectMany(u => u.Lessons).FirstOrDefault();
            route = lesson is null ? string.Empty : IPlatformApplication.Current!.Services.GetRequiredService<Services.Learner.LearnerGate>().IsOn(VinaFlash.Application.Learner.LearnerFeatures.FirstMinute)
                    ? $"first-minute?lesson={lesson.Id}" : $"lessonplayer?lessonId={lesson.Id}";
        }

        await Shell.Current.GoToAsync("..");
        if (route.Length > 0) await Shell.Current.GoToAsync(route);
    }

    private async Task FinishAsync()
    {
        _preferences.PendingFirstLessonPrompt = false;
        await Shell.Current.GoToAsync("..");
    }

    /// <summary>Flashy đứng yên một chỗ suốt các bước, chỉ đổi phản ứng theo câu hỏi.</summary>
    private void Heading(FlashyMood mood, string title, string? body = null)
    {
        if (FlashyView.Rests(mood))
        {
            _flashy.Rest(mood);
        }
        else
        {
            _flashy.Rest(FlashyMood.Idle);
            _ = _flashy.PlayAsync(mood);
        }

        _body.Add(Styled(title, "VfTitle"));
        if (body is not null) _body.Add(Styled(body, "VfBody"));
    }

    private static Label Styled(string text, string style)
    {
        var label = new Label { Text = text, HorizontalTextAlignment = TextAlignment.Center };
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }

    private void Primary(string text, Func<Task> action) => Primary(text, () => Safely.Run(action));

    private void Choice(string text, Func<Task> action) => Choice(text, () => Safely.Run(action));

    private void Primary(string text, Action action) =>
        Add(new PrimaryButton { Text = text, Command = Once(action) });

    private void Choice(string text, Action action) =>
        Add(new OutlinedButton { Text = text, Tone = ComponentTone.Accent, Command = Once(action) });

    /// <summary>Bấm đúp thì cú thứ hai rơi trúng bước vừa hiện ra: chỉ nhận bấm khi mắt đã kịp thấy, và hai lần bấm phải cách nhau.</summary>
    private Command Once(Action action)
    {
        var step = _step;
        long last = Environment.TickCount64;
        return new Command(() =>
        {
            if (_step != step || Environment.TickCount64 - last < 500) return;
            last = Environment.TickCount64;
            action();
        });
    }

    private void Add(View button)
    {
        _choices.Add(button);
        _body.Add(button);
    }
}
