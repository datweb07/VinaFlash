using VinaFlash.Mobile.Resources.Strings;
using System.Diagnostics;
using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Rewards;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>
/// Màn hình overlay ăn mừng từng sự kiện thưởng với animation 60fps thuần MAUI,
/// đi kèm âm thanh (SFX), rung nhẹ (Haptic) và tôn trọng chế độ giảm chuyển động (Reduce Motion).
/// </summary>
public partial class RewardCelebrationPage : ContentPage, ICelebration<double>
{

    private readonly RewardEvent _reward;
    private readonly ISoundEffectService _sound;
    private readonly IHapticFeedbackService _haptic;
    private readonly bool _reduceMotion;
    private readonly CelebrationCanvasDrawable _drawable = new();
    private readonly TaskCompletionSource<double> _tcs = new();

    private bool _closed;
    private bool _giftOpened;
    private bool _canDismissByBackdrop;
    private int _frameCount;
    private readonly Stopwatch _fpsStopwatch = new();

    /// <summary>
    /// Hoàn thành khi người dùng đóng màn ăn mừng; trả về FPS trung bình đo được (0 nếu Reduce Motion).
    /// </summary>
    public Task<double> ResultTask => _tcs.Task;

    public RewardCelebrationPage(
        RewardEvent reward,
        ISoundEffectService sound,
        IHapticFeedbackService haptic,
        bool reduceMotion)
    {
        InitializeComponent();

        _reward = reward;
        _sound = sound;
        _haptic = haptic;
        _reduceMotion = reduceMotion;

        ParticleCanvas.Drawable = _drawable;
        BindVisualContent();
    }

    private void BindVisualContent()
    {
        var style = ResolveStyle(_reward.Type);

        CategoryPill.BackgroundColor = style.SoftBg;
        CategoryLabel.Text = style.CategoryText;
        CategoryLabel.TextColor = style.AccentText;

        HeroGlowRing.Stroke = new SolidColorBrush(style.AccentColor);
        HeroGlowRing.BackgroundColor = style.SoftBg;
        HeroBadge.BackgroundColor = style.AccentColor;
        HeroBadge.Stroke = new SolidColorBrush(style.AccentShadow);
        HeroIconPath.Fill = new SolidColorBrush(Colors.White);
        HeroIconPath.Data = (Geometry?)new PathGeometryConverter().ConvertFromInvariantString(style.IconPathData);

        TitleLabel.Text = _reward.Title;
        SubtitleLabel.Text = _reward.Subtitle ?? string.Empty;
        SubtitleLabel.IsVisible = !string.IsNullOrWhiteSpace(_reward.Subtitle);
        ProvisionalBadge.IsVisible = _reward.IsProvisional;

        CounterLabel.TextColor = style.AccentColor;
        if (_reward.Type == RewardEventType.XpGained && _reward.Amount > 0)
        {
            CounterLabel.IsVisible = true;
            CounterLabel.Text = _reduceMotion ? $"+{_reward.Amount} XP" : "+0 XP";
        }
        else if (_reward.Type == RewardEventType.LessonCompleted && _reward.Amount > 0)
        {
            CounterLabel.IsVisible = true;
            CounterLabel.Text = _reduceMotion ? $"+{_reward.Amount} XP" : "+0 XP";
        }
        else if (_reward.Type == RewardEventType.StreakMilestone && _reward.Amount > 0)
        {
            CounterLabel.IsVisible = true;
            CounterLabel.Text = _reduceMotion ? string.Format(AppStrings.NgayFormat, _reward.Amount) : AppStrings.T0Ngay;
        }
        else if (_reward.Type is RewardEventType.CoinsReceived or RewardEventType.GemsReceived && _reward.Amount > 0)
        {
            string unit = _reward.Type == RewardEventType.CoinsReceived ? "XU" : AppStrings.KimCuong;
            CounterLabel.IsVisible = true;
            CounterLabel.Text = _reduceMotion ? $"+{_reward.Amount} {unit}" : $"+0 {unit}";
        }
        else
        {
            CounterLabel.IsVisible = false;
        }

        ActionButton.Tone = style.ButtonTone;
        if (_reward.Type == RewardEventType.GiftReceived)
        {
            ActionButton.Text = AppStrings.MoQua;
            ActionButton.Command = new Command(async () => await HandleGiftActionAsync());
        }
        else
        {
            ActionButton.Text = AppStrings.TiepTuc;
            ActionButton.Command = new Command(async () => await CloseAsync());
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_reduceMotion)
        {
            CelebrationCard.Opacity = 0;
            await Motion.Fade(CelebrationCard, 1);
            _sound.Play(ResolveSound(_reward.Type));
            _haptic.Play(HapticEffect.Success);
            _canDismissByBackdrop = _reward.Type != RewardEventType.GiftReceived;
            return;
        }

        CelebrationCard.Opacity = 0;
        CelebrationCard.Scale = 0.86;
        await Motion.PopIn(CelebrationCard, 0.86);

        if (_reward.Type == RewardEventType.GiftReceived)
        {
            StartGiftWiggle();
            _haptic.Play(HapticEffect.Tap);
            return;
        }

        PlayRewardChoreography();
        _canDismissByBackdrop = true;
    }

    private void PlayRewardChoreography()
    {
        _sound.Play(ResolveSound(_reward.Type));
        _haptic.Play(HapticEffect.Milestone);

        switch (_reward.Type)
        {
            case RewardEventType.LessonCompleted:
            case RewardEventType.DailyGoalReached:
                StartCanvas(CelebrationCanvasMode.Confetti, 2200);
                StartHeroPop();
                if (_reward.Amount > 0)
                {
                    StartNumberCounter(_reward.Amount, v => $"+{v} XP", 750);
                }
                break;

            case RewardEventType.XpGained:
                StartCanvas(CelebrationCanvasMode.Starburst, 1500);
                StartHeroPop();
                if (_reward.Amount > 0)
                {
                    StartNumberCounter(_reward.Amount, v => $"+{v} XP", 650);
                }
                break;

            case RewardEventType.StreakMilestone:
                StartCanvas(CelebrationCanvasMode.FlameEmbers, 2100);
                StartFlamePulse();
                if (_reward.Amount > 0)
                {
                    StartNumberCounter(_reward.Amount, v => string.Format(AppStrings.NgayFormat, v), 700);
                }
                break;

            case RewardEventType.BadgeUnlocked:
            case RewardEventType.MedalUnlocked:
            case RewardEventType.LeagueChanged:
            case RewardEventType.AvatarUnlocked:
                StartCanvas(CelebrationCanvasMode.Starburst, 2200);
                StartBadgeSpinAndGlow();
                break;

            case RewardEventType.ItemReceived:
            case RewardEventType.CoinsReceived:
            case RewardEventType.GemsReceived:
            case RewardEventType.EventReward:
                StartCanvas(CelebrationCanvasMode.SparkleFly, 1900);
                StartItemFlyToWallet();
                if (_reward.Type == RewardEventType.CoinsReceived && _reward.Amount > 0)
                {
                    StartNumberCounter(_reward.Amount, v => $"+{v} XU", 650);
                }
                else if (_reward.Type == RewardEventType.GemsReceived && _reward.Amount > 0)
                {
                    StartNumberCounter(_reward.Amount, v => string.Format(AppStrings.KimCuongFormat, v), 650);
                }
                break;

            default:
                StartCanvas(CelebrationCanvasMode.Confetti, 1800);
                StartHeroPop();
                break;
        }
    }

    private async void StartCanvas(CelebrationCanvasMode mode, uint durationMs)
    {
        if (_reduceMotion) return;

        _drawable.Configure(mode);
        _frameCount = 0;
        _fpsStopwatch.Restart();
        bool finished = await Motion.RunAsync(ParticleCanvas, "canvas", durationMs, t =>
        {
            _drawable.Progress = t;
            _frameCount++;
            ParticleCanvas.Invalidate();
        }, Easing.Linear);
        if (!finished) return;

        _fpsStopwatch.Stop();
        _drawable.IsActive = false;
        ParticleCanvas.Invalidate();
    }

    private void StartNumberCounter(int targetValue, Func<int, string> formatter, uint durationMs) =>
        _ = Motion.CountUp(CounterLabel, 0, targetValue, formatter, durationMs);

    private void Hero(double milliseconds, Action<double> step) => _ = Motion.RunAsync(HeroBadge, "hero", milliseconds, step, Easing.Linear);

    private void StartHeroPop() => Hero(680, t =>
    {
        HeroBadge.Scale = Motion.Keys(t, (0, 0.65), (0.6, 1.12), (1, 1));
        HeroGlowRing.Scale = Motion.Keys(t, (0, 0.7), (1, 1.25));
        HeroGlowRing.Opacity = Motion.Keys(t, (0, 0.65), (1, 0.12));
    });

    private void StartFlamePulse() => Hero(850, t =>
    {
        HeroBadge.Scale = Motion.Keys(t, (0, 0.85), (0.35, 1.2), (0.7, 0.96), (1, 1.06));
        HeroGlowRing.Scale = Motion.Keys(t, (0, 0.85), (0.5, 1.32), (1, 1.05));
    });

    private void StartBadgeSpinAndGlow() => Hero(900, t =>
    {
        HeroBadge.Rotation = 0;
        HeroBadge.RotationY = t >= 1 ? 0 : Motion.Keys(t, (0, 0), (0.75, 360));
        HeroBadge.Scale = Motion.Keys(t, (0, 0.75), (0.45, 1.16), (1, 1));
        HeroGlowRing.Scale = Motion.Keys(t, (0, 0.8), (1, 1.35));
        HeroGlowRing.Opacity = Motion.Keys(t, (0, 0.75), (1, 0.15));
    });

    /// <summary>Nhảy nhẹ lên phía góc trên phải rồi thu về vị trí hiển thị rõ ràng.</summary>
    private void StartItemFlyToWallet() => Hero(900, t =>
    {
        HeroBadge.Scale = Motion.Keys(t, (0, 0.7), (0.3, 1.15), (0.65, 1.15), (1, 1));
        HeroBadge.TranslationY = Motion.Keys(t, (0.3, 0), (0.65, -28), (1, 0));
        HeroBadge.TranslationX = Motion.Keys(t, (0.3, 0), (0.65, 22), (1, 0));
    });

    private void StartGiftWiggle() => Hero(750, t =>
        HeroBadge.Rotation = Motion.Keys(t, (0, 0), (0.2, -10), (0.4, 10), (0.6, -6), (0.8, 6), (1, 0)));

    private async Task HandleGiftActionAsync()
    {
        if (_giftOpened)
        {
            await CloseAsync();
            return;
        }

        _giftOpened = true;
        _canDismissByBackdrop = true;
        _sound.Play(SoundEffect.ChestOpen);
        _haptic.Play(HapticEffect.ChestOpen);

        // Chuyển icon hộp quà thành ngôi sao rực rỡ + tung pháo giấy
        const string openStarPath = "M12,17.27L18.18,21L16.54,13.97L22,9.24L14.81,8.62L12,2L9.19,8.62L2,9.24L7.45,13.97L5.82,21L12,17.27Z";
        HeroIconPath.Data = (Geometry?)new PathGeometryConverter().ConvertFromInvariantString(openStarPath);
        HeroBadge.BackgroundColor = ThemeTokenHelper.Themed("Gold");
        SubtitleLabel.Text = _reward.Amount > 1
            ? string.Format(AppStrings.ChucMungBanNhanDuocXFormat, _reward.Amount)
            : AppStrings.ChucMungPhanQuaDaDuoc;
        SubtitleLabel.IsVisible = true;
        ActionButton.Text = AppStrings.TuyetVoi;

        if (!_reduceMotion)
        {
            StartCanvas(CelebrationCanvasMode.Confetti, 2200);
            StartBadgeSpinAndGlow();
        }
    }

    private void OnHeroTapped(object? sender, TappedEventArgs e)
    {
        if (_reward.Type == RewardEventType.GiftReceived && !_giftOpened)
        {
            _ = HandleGiftActionAsync();
        }
    }

    private void OnBackdropTapped(object? sender, TappedEventArgs e)
    {
        if (_canDismissByBackdrop)
        {
            _ = CloseAsync();
        }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }

    private async Task CloseAsync()
    {
        if (_closed) return;
        _closed = true;

        Motion.Stop(ParticleCanvas, "canvas");
        Motion.Stop(CounterLabel, "count");
        Motion.Stop(HeroBadge, "hero");
        _fpsStopwatch.Stop();

        double measuredFps = _fpsStopwatch.Elapsed.TotalSeconds > 0.05 && _frameCount > 0
            ? Math.Round(_frameCount / _fpsStopwatch.Elapsed.TotalSeconds, 1)
            : 0;

        try
        {
            if (Shell.Current?.Navigation.ModalStack.Contains(this) == true)
            {
                await Shell.Current.Navigation.PopModalAsync(animated: false);
            }
        }
        finally
        {
            _tcs.TrySetResult(measuredFps);
        }
    }

    private static SoundEffect ResolveSound(RewardEventType type) => type switch
    {
        RewardEventType.LessonCompleted => SoundEffect.LessonDone,
        RewardEventType.DailyGoalReached => SoundEffect.Combo10,
        RewardEventType.StreakMilestone => SoundEffect.StreakMilestone,
        RewardEventType.BadgeUnlocked or RewardEventType.MedalUnlocked or RewardEventType.AvatarUnlocked => SoundEffect.Badge,
        RewardEventType.GiftReceived => SoundEffect.ChestOpen,
        RewardEventType.LeagueChanged => SoundEffect.LeagueUp,
        RewardEventType.CoinsReceived => SoundEffect.Coin,
        RewardEventType.GemsReceived => SoundEffect.Gem,
        RewardEventType.EventReward => SoundEffect.EventLight,
        _ => SoundEffect.Combo5
    };

    private static CelebrationVisualStyle ResolveStyle(RewardEventType type) => type switch
    {
        RewardEventType.LessonCompleted => new(
            AppStrings.HoanThanhBaiHoc,
            ThemeTokenHelper.Themed("Primary"),
            ThemeTokenHelper.Themed("PrimaryShadow"),
            ThemeTokenHelper.Themed("PrimarySoft"),
            ThemeTokenHelper.Pick("PrimaryShadowLight", "PrimaryLight"),
            ComponentTone.Success,
            "M19,5H17V3H7V5H5C3.9,5 3,5.9 3,7V8C3,10.55 4.92,12.63 7.39,12.94C8.02,14.44 9.37,15.57 11,15.9V19H7V21H17V19H13V15.9C14.63,15.57 15.98,14.44 16.61,12.94C19.08,12.63 21,10.55 21,8V7C21,5.9 20.1,5 19,5Z"),

        RewardEventType.XpGained => new(
            AppStrings.DiemKinhNghiem,
            ThemeTokenHelper.Themed("Gold"),
            ThemeTokenHelper.Themed("GoldShadow"),
            ThemeTokenHelper.Themed("WarningSoft"),
            ThemeTokenHelper.Themed("WarningText"),
            ComponentTone.Success,
            "M13,2L3,14H12L11,22L21,10H12L13,2Z"),

        RewardEventType.DailyGoalReached => new(
            AppStrings.MucTieuHangNgay,
            ThemeTokenHelper.Themed("Secondary"),
            ThemeTokenHelper.Themed("SecondaryShadow"),
            ThemeTokenHelper.Themed("SecondarySoft"),
            ThemeTokenHelper.Themed("SecondaryText"),
            ComponentTone.Accent,
            "M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M11,16.5L6.5,12L7.91,10.59L11,13.67L16.59,8.09L18,9.5L11,16.5Z"),

        RewardEventType.StreakMilestone => new(
            AppStrings.MocChuoiNgayHoc,
            ThemeTokenHelper.Themed("Warning"),
            ThemeTokenHelper.Themed("WarningText"),
            ThemeTokenHelper.Themed("WarningSoft"),
            ThemeTokenHelper.Themed("WarningText"),
            ComponentTone.Success,
            "M13.5,0.67C13.5,0.67 14.24,3.32 14.24,5.47C14.24,7.53 12.89,9.2 10.83,9.2C8.76,9.2 7.2,7.53 7.2,5.47L7.23,5.11C5.21,7.51 4,10.62 4,14C4,18.42 7.58,22 12,22C16.42,22 20,18.42 20,14C20,8.61 17.41,3.8 13.5,0.67Z"),

        RewardEventType.BadgeUnlocked or RewardEventType.MedalUnlocked or RewardEventType.AvatarUnlocked => new(
            type == RewardEventType.MedalUnlocked ? AppStrings.HuanChuongMoi : AppStrings.HuyHieuMoi,
            ThemeTokenHelper.Themed("Achievement"),
            Color.FromArgb("#A355DB"),
            Color.FromArgb("#F5E8FF"),
            Color.FromArgb("#7D32B8"),
            ComponentTone.Accent,
            "M12,17.27L18.18,21L16.54,13.97L22,9.24L14.81,8.62L12,2L9.19,8.62L2,9.24L7.45,13.97L5.82,21L12,17.27Z"),

        RewardEventType.GiftReceived => new(
            AppStrings.HopQuaBatNgo,
            ThemeTokenHelper.Themed("Error"),
            ThemeTokenHelper.Themed("ErrorShadow"),
            ThemeTokenHelper.Themed("ErrorSoft"),
            ThemeTokenHelper.Pick("ErrorShadowLight", "ErrorLight"),
            ComponentTone.Success,
            "M20,6H17.82C17.93,5.69 18,5.35 18,5A3,3 0 0,0 15,2C13.95,2 13.04,2.54 12.5,3.35L12,4.02L11.5,3.34C10.96,2.54 10.05,2 9,2A3,3 0 0,0 6,5C6,5.35 6.07,5.69 6.18,6H4A2,2 0 0,0 2,8V11A2,2 0 0,0 4,13V19A2,2 0 0,0 6,21H18A2,2 0 0,0 20,19V13A2,2 0 0,0 22,11V8A2,2 0 0,0 20,6M11,19H6V13H11V19M18,19H13V13H18V19Z"),

        RewardEventType.LeagueChanged => new(
            AppStrings.ThangHangGiaiDau,
            ThemeTokenHelper.Themed("Secondary"),
            ThemeTokenHelper.Themed("SecondaryShadow"),
            ThemeTokenHelper.Themed("SecondarySoft"),
            ThemeTokenHelper.Themed("SecondaryText"),
            ComponentTone.Accent,
            "M12,1L3,5V11C3,16.55 6.84,21.74 12,23C17.16,21.74 21,16.55 21,11V5L12,1Z"),

        _ => new(
            AppStrings.VatPhamMoi,
            ThemeTokenHelper.Themed("Gold"),
            ThemeTokenHelper.Themed("GoldShadow"),
            ThemeTokenHelper.Themed("WarningSoft"),
            ThemeTokenHelper.Themed("WarningText"),
            ComponentTone.Success,
            "M16,6H13V3H11V6H8L12,10L16,6M4,18V20H20V18H4M12,12A3,3 0 0,0 9,15A3,3 0 0,0 12,18A3,3 0 0,0 15,15A3,3 0 0,0 12,12Z")
    };

    private sealed record CelebrationVisualStyle(
        string CategoryText,
        Color AccentColor,
        Color AccentShadow,
        Color SoftBg,
        Color AccentText,
        ComponentTone ButtonTone,
        string IconPathData);
}
