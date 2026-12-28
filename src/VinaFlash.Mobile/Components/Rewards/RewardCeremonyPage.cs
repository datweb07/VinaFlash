using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>Kịch bản một màn ăn mừng.</summary>
public sealed record CeremonyScript(CeremonyStage Stage, string Title, string? Subtitle)
{
    /// <summary>Tia sáng xoay và pháo giấy; chỉ dành cho chuyện hiếm.</summary>
    public bool Grand { get; init; }

    /// <summary>Tia lửa nhỏ quanh vật thể. Trụ hạng, xuống hạng thì tắt.</summary>
    public bool Sparks { get; init; } = true;

    public SoundEffect? Sound { get; init; }
    public bool IsProvisional { get; init; }

    /// <summary>Số chạy lên dưới tiêu đề.</summary>
    public (int Amount, Func<int, string> Format)? Counter { get; init; }

    /// <summary>Phần thêm dưới dòng chữ, diễn cùng lúc cao trào.</summary>
    public RankClimbView? Climb { get; init; }

    public string ActionText { get; init; } = AppStrings.TiepTuc;

    /// <summary>Việc của nút chính; trả câu báo lỗi, hoặc null nếu xong. Không có thì nút chỉ đóng màn.</summary>
    public Func<Task<string?>>? Action { get; init; }

    /// <summary>Chữ của nút phụ; chỉ có khi nút chính làm một việc thật.</summary>
    public string? DismissText { get; init; }
}

/// <summary>
/// Màn ăn mừng toàn màn hình dùng chung. Bốn nhịp: lấy đà, cao trào, chữ và số, rồi nút.
/// Chạm lần đầu nhảy tới khung cuối. Trả về true nếu việc của nút chính đã xong.
/// </summary>
public sealed class RewardCeremonyPage : ContentPage, ICelebration<bool>
{
    private readonly CeremonyScript _script;
    private readonly ISoundEffectService _sound;
    private readonly IHapticFeedbackService _haptic;
    private readonly TaskCompletionSource<bool> _result = new();
    private readonly CancellationTokenSource _skip = new();
    private readonly Grid _root = new();
    private readonly GraphicsView _rays;
    private readonly ParticleView _sparks = new(new SparkBurst()) { WidthRequest = 640, HeightRequest = 640 };
    private readonly ParticleView _confetti = new(new ConfettiCannon());
    private readonly VerticalStackLayout _words;
    private readonly Label? _counter;
    private readonly Label _error;
    private readonly PrimaryButton _action;
    private readonly OutlinedButton? _dismiss;
    private bool _started;
    private bool _busy;
    private bool _closed;

    public RewardCeremonyPage(CeremonyScript script, ISoundEffectService sound, IHapticFeedbackService haptic)
    {
        _script = script;
        _sound = sound;
        _haptic = haptic;
        this.CoverScreen();
        BackgroundColor = Colors.Transparent;
        _root.BackgroundColor = ThemeTokenHelper.Get("CelebrationScrimColor");
        _root.Opacity = 0;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);

        _rays = new GraphicsView { Drawable = new LightRays(), WidthRequest = 460, HeightRequest = 460, Opacity = 0, InputTransparent = true };
        AutomationProperties.SetIsInAccessibleTree(_rays, false);
        _sparks.Slowed += Calm;
        _confetti.Slowed += Calm;

        var title = Line("VfDisplay", script.Title);
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level1);
        _words = new VerticalStackLayout { Spacing = DesignTokens.Space8, Padding = new Thickness(DesignTokens.Space24, 0), InputTransparent = true, Children = { title } };
        if (script.Counter is { } counter)
        {
            _counter = Line("VfTitle", counter.Format(counter.Amount));
            _counter.TextColor = ThemeTokenHelper.Get("GoldLight");
            _words.Add(_counter);
        }

        if (!string.IsNullOrWhiteSpace(script.Subtitle)) _words.Add(Line("VfBody", script.Subtitle));
        if (script.IsProvisional) _words.Add(Provisional());
        if (script.Climb is { } climb)
        {
            climb.Margin = new Thickness(0, DesignTokens.Space16, 0, 0);
            _words.Add(climb);
        }

        _error = Line("VfBody", string.Empty);
        _error.IsVisible = false;
        _action = new PrimaryButton { Text = script.ActionText, Command = Safely.Command(async () => await ActAsync()) };
        var buttons = new VerticalStackLayout
        {
            MaximumWidthRequest = PageTransitions.Readable,
            Spacing = DesignTokens.Space8,
            Margin = new Thickness(DesignTokens.Space24, DesignTokens.Space16, DesignTokens.Space24, DesignTokens.Space32),
            Children = { _error, _action }
        };
        if (script.DismissText is { } later)
        {
            _dismiss = new OutlinedButton { Text = later, IsTextOnly = true, IsOnScrim = true, Command = Safely.Command(async () => await CloseAsync(false)) };
            buttons.Add(_dismiss);
        }

        Hide(_words);
        Hide(_action);
        if (_dismiss is not null) Hide(_dismiss);

        // Cột giữa: hình ở trên, chữ ở dưới. Chữ cỡ lớn dài quá thì hình tự nhường chỗ chứ không đè nút.
        var stage = new Grid { Children = { _rays, script.Stage, _sparks } };
        foreach (View layer in new View[] { _rays, _sparks }) layer.HorizontalOptions = layer.VerticalOptions = LayoutOptions.Center;
        _root.RowDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(new GridLength(0.35, GridUnitType.Star)), new(GridLength.Auto)];
        _root.Add(stage);
        _root.Add(_words, 0, 1);
        _root.Add(buttons, 0, 3);
        _root.Add(_confetti);
        Grid.SetRowSpan(_confetti, 4);
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => _skip.Cancel();
        _root.GestureRecognizers.Add(tap);
        Content = _root;
    }

    public Task<bool> ResultTask => _result.Task;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(AppearAsync);
    }

    private async Task AppearAsync()
    {
        if (_started) return;
        _started = true;
        _sound.Preload();
        await Motion.ShownAsync(_root);
        SemanticScreenReader.Default.Announce($"{_script.Title}. {_script.Subtitle}");
        _ = Motion.Fade(_root, 1, MotionTokens.Standard);
        await _script.Stage.ReadyAsync();
        if (Motion.Reduced)
        {
            _script.Stage.Opacity = 0;
            _ = Motion.Fade(_script.Stage, 1);
        }

        await _script.Stage.PlayAsync(Peak, _skip.Token);
        if (_closed) return;
        ShowButtons();
    }

    /// <summary>Cao trào: tiếng, rung, ánh sáng và chữ cùng một nhịp.</summary>
    private void Peak()
    {
        if (_closed) return;
        if (_script.Sound is { } sound) _sound.Play(sound);
        _haptic.Play(_script.Grand ? HapticEffect.Milestone : HapticEffect.Success);
        if (_script.Grand)
        {
            _ = Motion.Fade(_rays, 1, MotionTokens.Emphasis);
            Motion.Loop(_rays, "spin", 24000, t => _rays.Rotation = 360 * t);
            _ = _confetti.PlayAsync(1600, _skip.Token);
        }

        if (_script.Sparks) _ = _sparks.PlayAsync(MotionTokens.CelebrateShort, _skip.Token);
        _ = Motion.PopIn(_words, 0.7, _skip.Token);
        if (_counter is not null && _script.Counter is { } c) _ = Motion.CountUp(_counter, 0, c.Amount, c.Format);
        if (_script.Climb is { } climb) _ = climb.PlayAsync(_skip.Token);
    }

    private void Calm() => Motion.Stop(_rays, "spin");

    private void ShowButtons()
    {
        foreach (View? button in new View?[] { _action, _dismiss })
        {
            if (button is null) continue;
            button.InputTransparent = false;
            _ = Motion.PopIn(button, 0.9);
        }

        if (_action.Handler is not null) _action.SetSemanticFocus();
    }

    private async Task ActAsync()
    {
        if (_busy || _closed) return;
        if (_script.Action is not { } act)
        {
            await CloseAsync(true);
            return;
        }

        _busy = true;
        _action.IsLoading = true;
        try
        {
            string? error = await act();
            if (error is null)
            {
                await CloseAsync(true);
                return;
            }

            _sound.Play(SoundEffect.Wrong);
            _haptic.Play(HapticEffect.Error);
            _error.Text = error;
            _error.IsVisible = true;
            _action.Text = AppStrings.ThuLai2;
            SemanticScreenReader.Default.Announce(error);
        }
        finally
        {
            _busy = false;
            _action.IsLoading = false;
        }
    }

#if DEBUG || VF_LAB
    /// <summary>Phòng thử: chờ diễn xong rồi đóng.</summary>
    public async Task PlayOnceAsync()
    {
        while (_action.Opacity < 1) await Task.Delay(50);
        await CloseAsync(false);
    }
#endif

    /// <summary>Phím quay lại: lần đầu nhảy tới khung cuối, lần sau đóng.</summary>
    protected override bool OnBackButtonPressed()
    {
        if (_action.InputTransparent) _skip.Cancel();
        else if (!_busy) _ = CloseAsync(false);
        return true;
    }

    private async Task CloseAsync(bool done)
    {
        if (_closed) return;
        _closed = true;
        await _skip.CancelAsync();
        try
        {
            await Motion.Fade(_root, 0, MotionTokens.Exit);
            if (Shell.Current?.Navigation.ModalStack.Contains(this) == true) await Shell.Current.Navigation.PopModalAsync(animated: false);
        }
        finally
        {
            _result.TrySetResult(done);
        }
    }

    private static void Hide(View view)
    {
        view.Opacity = 0;
        view.InputTransparent = true;
    }

    private static Label Line(string style, string text)
    {
        var label = new Label { Text = text, HorizontalTextAlignment = TextAlignment.Center };
        label.SetDynamicResource(StyleProperty, style);
        label.TextColor = ThemeTokenHelper.Get("OnColor");
        return label;
    }

    private static Border Provisional()
    {
        var label = Line("VfLabel", AppStrings.TamTinhChoXacNhan);
        label.TextColor = ThemeTokenHelper.Get("WarningLight");
        return new Border
        {
            Content = label,
            HorizontalOptions = LayoutOptions.Center,
            Padding = new Thickness(DesignTokens.Space12, DesignTokens.Space4),
            BackgroundColor = ThemeTokenHelper.Get("WarningSoftDark"),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusSmall }
        };
    }
}
