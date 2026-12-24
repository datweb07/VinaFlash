using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

public partial class LearnPage : ContentPage
{
    private const string RingPulseAnimName = "RingPulseAnim";
    private readonly LearnViewModel _viewModel;
    private readonly List<VisualElement> _pulsingRings = new();

    public LearnPage(LearnViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await ShowFirstRunAsync();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        foreach (var ring in _pulsingRings)
        {
            ring.AbortAnimation(RingPulseAnimName);
        }
        _pulsingRings.Clear();
    }

    /// <summary>
    /// Chỉ vòng ngoài (PulseRing) zoom ra / zoom vào nhịp thở bằng MAUI Animation gốc (không dùng while loop, không block UI thread).
    /// Nút 3D bên trong đứng yên hoàn toàn.
    /// </summary>
    private void OnPulseRingLoaded(object? sender, EventArgs e)
    {
        if (sender is not VisualElement ring) return;
        if (ring.BindingContext is not LessonNodeViewModel { IsCurrent: true }) return;

        ring.AbortAnimation(RingPulseAnimName);

        var pulse = new Animation
        {
            { 0.0, 0.5, new Animation(v => ring.Scale = v, 0.94, 1.09, Easing.SinInOut) },
            { 0.5, 1.0, new Animation(v => ring.Scale = v, 1.09, 0.94, Easing.SinInOut) },
            { 0.0, 0.5, new Animation(v => ring.Opacity = v, 1.0, 0.55, Easing.SinInOut) },
            { 0.5, 1.0, new Animation(v => ring.Opacity = v, 0.55, 1.0, Easing.SinInOut) }
        };

        pulse.Commit(ring, RingPulseAnimName, rate: 16, length: 1500, repeat: () => ring.IsLoaded);
        if (!_pulsingRings.Contains(ring))
        {
            _pulsingRings.Add(ring);
        }
    }

    private void OnPulseRingUnloaded(object? sender, EventArgs e)
    {
        if (sender is not VisualElement ring) return;
        ring.AbortAnimation(RingPulseAnimName);
        _pulsingRings.Remove(ring);
    }

    private void OnLessonNodeClicked(object? sender, EventArgs e)
    {
        if (sender is not VisualElement element) return;
        if (element.BindingContext is not LessonNodeViewModel node) return;

        _viewModel.OpenLessonCommand.Execute(node);
    }

    private void OnGuideClicked(object? sender, EventArgs e)
    {
        if (sender is not VisualElement element) return;
        if (element.BindingContext is not UnitRoadmapViewModel unit) return;

        _viewModel.OpenGuideSheetCommand.Execute(unit);
    }

    private void OnStageTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not VisualElement element) return;
        if (element.BindingContext is not StageRoadmapViewModel stage) return;

        _viewModel.SelectStageCommand.Execute(stage);
    }

    /// <summary>Mở phần chào mừng cho người mới, và lời mời lưu tiến độ sau bài đầu tiên.</summary>
    private static async Task ShowFirstRunAsync()
    {
        var services = IPlatformApplication.Current!.Services;
        var preferences = services.GetRequiredService<IAppPreferencesService>();
        var stats = await services.GetRequiredService<ILocalLearningRepository>().GetProfileStatsAsync();
        var token = await services.GetRequiredService<ITokenStorageService>().GetAccessTokenAsync();
        WidgetStateBridge.UpdateWidgetSnapshot(stats.CurrentStreak, stats.TodayXp, stats.DailyGoalXp, stats.StreakValidThroughLocal);

        if (FirstRunPolicy.ShouldShowOnboarding(preferences.OnboardingCompleted, !string.IsNullOrWhiteSpace(token), stats.TotalXp))
        {
            await Shell.Current.GoToAsync("onboarding");
        }
        else if (FirstRunPolicy.ShouldShowAfterFirstLesson(preferences.PendingFirstLessonPrompt, stats.TotalXp))
        {
            await Shell.Current.GoToAsync("onboarding?mode=after");
        }
    }
}
