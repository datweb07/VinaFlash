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
    private readonly VerticalStackLayout _body = new() { Spacing = 16, Padding = 24, VerticalOptions = LayoutOptions.Center };
    private Step _step = Step.Welcome;

    public OnboardingPage(
        IAppPreferencesService preferences,
        ILocalLearningRepository learning,
        ITokenStorageService tokens,
        IDailyReminderService reminder)
    {
        _preferences = preferences;
        _learning = learning;
        _tokens = tokens;
        _reminder = reminder;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);
        Content = new ScrollView { Content = _body };
        Show(Step.Welcome);
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("mode", out var mode) && mode?.ToString() == "after") Show(Step.Save);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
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
        _step = step;
        _body.Clear();

        switch (step)
        {
            case Step.Welcome:
                Heading("flashy_hello.png", AppStrings.WelcomeTitle, AppStrings.WelcomeBody);
                Primary(AppStrings.Start, () => Show(Step.Reason));
                break;

            case Step.Reason:
                Heading("flashy_thinking.png", AppStrings.ReasonTitle);
                foreach (var reason in new[] { AppStrings.ReasonWork, AppStrings.ReasonStudy, AppStrings.ReasonTravel, AppStrings.ReasonFun })
                {
                    Choice(reason, () => { _preferences.LearnReason = reason; Show(Step.Goal); });
                }

                break;

            case Step.Goal:
                Heading("flashy_cheer.png", AppStrings.GoalTitle);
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
                Heading("flashy_happy.png", AppStrings.LevelTitle);
                Primary(AppStrings.LevelNew, async () => await StartLearningAsync(placement: false));
                Choice(AppStrings.LevelSome, async () => await StartLearningAsync(placement: true));
                break;

            case Step.Save:
                Heading("flashy_celebrate.png", AppStrings.SaveTitle, AppStrings.SaveBody);
                Primary(AppStrings.SignUp, () => _ = Shell.Current.GoToAsync("auth?mode=register"));
                Choice(AppStrings.Later, () => Show(Step.Reminder));
                break;

            case Step.Reminder:
                Heading("ic_bell.png", AppStrings.ReminderTitle, AppStrings.ReminderBody);
                Primary(AppStrings.ReminderAllow, async () =>
                {
                    var (granted, _) = await _reminder.ConfigureDailyReminderAsync(true, _preferences.DailyReminderTime);
                    _preferences.DailyReminderEnabled = granted;
                    await FinishAsync();
                });
                Choice(AppStrings.Later, async () => await FinishAsync());
                break;
        }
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
            route = lesson is null ? string.Empty : $"lessonplayer?lessonId={lesson.Id}";
        }

        await Shell.Current.GoToAsync("..");
        if (route.Length > 0) await Shell.Current.GoToAsync(route);
    }

    private async Task FinishAsync()
    {
        _preferences.PendingFirstLessonPrompt = false;
        await Shell.Current.GoToAsync("..");
    }

    private void Heading(string art, string title, string? body = null)
    {
        _body.Add(new Image { Source = art, WidthRequest = 140, HeightRequest = 140, HorizontalOptions = LayoutOptions.Center });
        _body.Add(Styled(title, "VfTitle"));
        if (body is not null) _body.Add(Styled(body, "VfBody"));
    }

    private static Label Styled(string text, string style)
    {
        var label = new Label { Text = text, HorizontalTextAlignment = TextAlignment.Center };
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }

    private void Primary(string text, Action action) =>
        _body.Add(new PrimaryButton { Text = text, Command = new Command(action) });

    private void Choice(string text, Action action) =>
        _body.Add(new OutlinedButton { Text = text, Tone = ComponentTone.Accent, Command = new Command(action) });
}
