using VinaFlash.Mobile.Resources.Strings;
using System.Diagnostics;
using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Rewards;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>
/// Màn hình overlay ăn mừng từng sự kiện thưởng với animation 60fps thuần MAUI,
/// đi kèm âm thanh (SFX), rung nhẹ (Haptic) và tôn trọng chế độ giảm chuyển động (Reduce Motion).
/// </summary>
public partial class RewardCelebrationPage : ContentPage
{
    private const string CanvasAnimName = "RewardCanvasAnim";
    private const string CounterAnimName = "RewardCounterAnim";
    private const string HeroAnimName = "RewardHeroAnim";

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
            await CelebrationCard.FadeToAsync(1.0, 80, Easing.Linear);
            _sound.Play(ResolveSound(_reward.Type));
            _haptic.TriggerClick();
            _canDismissByBackdrop = _reward.Type != RewardEventType.GiftReceived;
            return;
        }

        CelebrationCard.Opacity = 0;
        CelebrationCard.Scale = 0.86;
        await Task.WhenAll(
            CelebrationCard.FadeToAsync(1.0, 170, Easing.CubicOut),
            CelebrationCard.ScaleToAsync(1.0, 220, Easing.SpringOut));

        if (_reward.Type == RewardEventType.GiftReceived)
        {
            StartGiftWiggle();
            _haptic.TriggerClick();
            return;
        }

        PlayRewardChoreography();
        _canDismissByBackdrop = true;
    }

    private void PlayRewardChoreography()
    {
        _sound.Play(ResolveSound(_reward.Type));
        _haptic.TriggerCelebration();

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

    private void StartCanvas(CelebrationCanvasMode mode, uint durationMs)
    {
        if (_reduceMotion) return;

        this.AbortAnimation(CanvasAnimName);
        _drawable.Configure(mode);
        _frameCount = 0;
        _fpsStopwatch.Restart();

        var anim = new Animation(v =>
        {
            _drawable.Progress = v;
            _frameCount++;
            ParticleCanvas.Invalidate();
        }, 0.0, 1.0);

        anim.Commit(
            owner: this,
            name: CanvasAnimName,
            rate: 16, // ~60fps
            length: durationMs,
            easing: Easing.Linear,
            finished: (_, _) =>
            {
                _fpsStopwatch.Stop();
                _drawable.IsActive = false;
                ParticleCanvas.Invalidate();
            });
    }

    private void StartNumberCounter(int targetValue, Func<int, string> formatter, uint durationMs)
    {
        this.AbortAnimation(CounterAnimName);
        var anim = new Animation(v =>
        {
            int current = (int)Math.Round(v * targetValue);
            CounterLabel.Text = formatter(current);
        }, 0.0, 1.0);

        anim.Commit(this, CounterAnimName, rate: 16, length: durationMs, easing: Easing.CubicOut);
    }

    private void StartHeroPop()
    {
        HeroBadge.Scale = 0.65;
        HeroGlowRing.Scale = 0.7;

        var parent = new Animation
        {
            { 0.0, 0.6, new Animation(v => HeroBadge.Scale = v, 0.65, 1.12, Easing.CubicOut) },
            { 0.6, 1.0, new Animation(v => HeroBadge.Scale = v, 1.12, 1.0, Easing.CubicInOut) },
            { 0.0, 1.0, new Animation(v => HeroGlowRing.Scale = v, 0.7, 1.25, Easing.CubicOut) },
            { 0.0, 1.0, new Animation(v => HeroGlowRing.Opacity = v, 0.65, 0.12, Easing.CubicOut) }
        };
        parent.Commit(this, HeroAnimName, 16, 680);
    }

    private void StartFlamePulse()
    {
        var pulse = new Animation
        {
            { 0.0, 0.35, new Animation(v => HeroBadge.Scale = v, 0.85, 1.2, Easing.CubicOut) },
            { 0.35, 0.7, new Animation(v => HeroBadge.Scale = v, 1.2, 0.96, Easing.CubicInOut) },
            { 0.7, 1.0, new Animation(v => HeroBadge.Scale = v, 0.96, 1.06, Easing.CubicOut) },
            { 0.0, 0.5, new Animation(v => HeroGlowRing.Scale = v, 0.85, 1.32, Easing.CubicOut) },
            { 0.5, 1.0, new Animation(v => HeroGlowRing.Scale = v, 1.32, 1.05, Easing.CubicInOut) }
        };
        pulse.Commit(this, HeroAnimName, 16, 850);
    }

    private void StartBadgeSpinAndGlow()
    {
        var spin = new Animation
        {
            { 0.0, 0.75, new Animation(v => HeroBadge.RotationY = v, 0, 360, Easing.CubicOut) },
            { 0.0, 0.45, new Animation(v => HeroBadge.Scale = v, 0.75, 1.16, Easing.CubicOut) },
            { 0.45, 1.0, new Animation(v => HeroBadge.Scale = v, 1.16, 1.0, Easing.SpringOut) },
            { 0.0, 1.0, new Animation(v => HeroGlowRing.Scale = v, 0.8, 1.35, Easing.CubicOut) },
            { 0.0, 1.0, new Animation(v => HeroGlowRing.Opacity = v, 0.75, 0.15, Easing.CubicOut) }
        };
        spin.Commit(this, HeroAnimName, 16, 900);
    }

    private void StartItemFlyToWallet()
    {
        // Nhảy nhẹ lên phía góc trên phải rồi thu về vị trí hiển thị rõ ràng
        var fly = new Animation
        {
            { 0.0, 0.3, new Animation(v => HeroBadge.Scale = v, 0.7, 1.15, Easing.CubicOut) },
            { 0.3, 0.65, new Animation(v => HeroBadge.TranslationY = v, 0, -28, Easing.CubicOut) },
            { 0.3, 0.65, new Animation(v => HeroBadge.TranslationX = v, 0, 22, Easing.CubicOut) },
            { 0.65, 1.0, new Animation(v => HeroBadge.TranslationY = v, -28, 0, Easing.BounceOut) },
            { 0.65, 1.0, new Animation(v => HeroBadge.TranslationX = v, 22, 0, Easing.CubicOut) },
            { 0.65, 1.0, new Animation(v => HeroBadge.Scale = v, 1.15, 1.0, Easing.CubicOut) }
        };
        fly.Commit(this, HeroAnimName, 16, 900);
    }

    private void StartGiftWiggle()
    {
        var wiggle = new Animation
        {
            { 0.0, 0.2, new Animation(v => HeroBadge.Rotation = v, 0, -10, Easing.SinInOut) },
            { 0.2, 0.4, new Animation(v => HeroBadge.Rotation = v, -10, 10, Easing.SinInOut) },
            { 0.4, 0.6, new Animation(v => HeroBadge.Rotation = v, 10, -6, Easing.SinInOut) },
            { 0.6, 0.8, new Animation(v => HeroBadge.Rotation = v, -6, 6, Easing.SinInOut) },
            { 0.8, 1.0, new Animation(v => HeroBadge.Rotation = v, 6, 0, Easing.SinInOut) }
        };
        wiggle.Commit(this, HeroAnimName, 16, 750);
    }

    private async Task HandleGiftActionAsync()
    {
        if (_giftOpened)
        {
            await CloseAsync();
            return;
        }

        _giftOpened = true;
        _canDismissByBackdrop = true;
        _sound.Play(RewardSoundEffect.GiftOpen);
        _haptic.TriggerCelebration();

        // Chuyển icon hộp quà thành ngôi sao rực rỡ + tung pháo giấy
        const string openStarPath = "M12,17.27L18.18,21L16.54,13.97L22,9.24L14.81,8.62L12,2L9.19,8.62L2,9.24L7.45,13.97L5.82,21L12,17.27Z";
        HeroIconPath.Data = (Geometry?)new PathGeometryConverter().ConvertFromInvariantString(openStarPath);
        HeroBadge.BackgroundColor = ThemeTokenHelper.GetColor("GoldLight", "GoldDark", Color.FromArgb("#FFC800"));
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

        this.AbortAnimation(CanvasAnimName);
        this.AbortAnimation(CounterAnimName);
        this.AbortAnimation(HeroAnimName);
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

    private static RewardSoundEffect ResolveSound(RewardEventType type) => type switch
    {
        RewardEventType.XpGained => RewardSoundEffect.XpGain,
        RewardEventType.LessonCompleted => RewardSoundEffect.LessonComplete,
        RewardEventType.DailyGoalReached => RewardSoundEffect.DailyGoal,
        RewardEventType.StreakMilestone => RewardSoundEffect.StreakFlame,
        RewardEventType.BadgeUnlocked or RewardEventType.MedalUnlocked or RewardEventType.AvatarUnlocked => RewardSoundEffect.BadgeUnlock,
        RewardEventType.GiftReceived => RewardSoundEffect.GiftOpen,
        RewardEventType.LeagueChanged => RewardSoundEffect.LeagueUp,
        _ => RewardSoundEffect.ItemFly
    };

    private static CelebrationVisualStyle ResolveStyle(RewardEventType type) => type switch
    {
        RewardEventType.LessonCompleted => new(
            AppStrings.HoanThanhBaiHoc,
            ThemeTokenHelper.GetColor("PrimaryLight", "PrimaryDark", Color.FromArgb("#58CC02")),
            ThemeTokenHelper.GetColor("PrimaryShadowLight", "PrimaryShadowDark", Color.FromArgb("#58A700")),
            ThemeTokenHelper.GetColor("PrimarySoftLight", "PrimarySoftDark", Color.FromArgb("#D7FFB8")),
            ThemeTokenHelper.GetColor("PrimaryShadowLight", "PrimaryLight", Color.FromArgb("#3E8E00")),
            ComponentTone.Success,
            "M19,5H17V3H7V5H5C3.9,5 3,5.9 3,7V8C3,10.55 4.92,12.63 7.39,12.94C8.02,14.44 9.37,15.57 11,15.9V19H7V21H17V19H13V15.9C14.63,15.57 15.98,14.44 16.61,12.94C19.08,12.63 21,10.55 21,8V7C21,5.9 20.1,5 19,5Z"),

        RewardEventType.XpGained => new(
            AppStrings.DiemKinhNghiem,
            ThemeTokenHelper.GetColor("GoldLight", "GoldDark", Color.FromArgb("#FFC800")),
            ThemeTokenHelper.GetColor("GoldShadowLight", "GoldShadowDark", Color.FromArgb("#E5B200")),
            ThemeTokenHelper.GetColor("WarningSoftLight", "WarningSoftDark", Color.FromArgb("#FFF3DB")),
            ThemeTokenHelper.GetColor("WarningTextLight", "WarningTextDark", Color.FromArgb("#C47000")),
            ComponentTone.Success,
            "M13,2L3,14H12L11,22L21,10H12L13,2Z"),

        RewardEventType.DailyGoalReached => new(
            AppStrings.MucTieuHangNgay,
            ThemeTokenHelper.GetColor("SecondaryLight", "SecondaryDark", Color.FromArgb("#1CB0F6")),
            ThemeTokenHelper.GetColor("SecondaryShadowLight", "SecondaryShadowDark", Color.FromArgb("#1899D6")),
            ThemeTokenHelper.GetColor("SecondarySoftLight", "SecondarySoftDark", Color.FromArgb("#DDF4FF")),
            ThemeTokenHelper.GetColor("SecondaryTextLight", "SecondaryTextDark", Color.FromArgb("#06658D")),
            ComponentTone.Accent,
            "M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M11,16.5L6.5,12L7.91,10.59L11,13.67L16.59,8.09L18,9.5L11,16.5Z"),

        RewardEventType.StreakMilestone => new(
            AppStrings.MocChuoiNgayHoc,
            ThemeTokenHelper.GetColor("WarningLight", "WarningDark", Color.FromArgb("#FF9600")),
            ThemeTokenHelper.GetColor("WarningTextLight", "WarningTextDark", Color.FromArgb("#C47000")),
            ThemeTokenHelper.GetColor("WarningSoftLight", "WarningSoftDark", Color.FromArgb("#FFF3DB")),
            ThemeTokenHelper.GetColor("WarningTextLight", "WarningTextDark", Color.FromArgb("#C47000")),
            ComponentTone.Success,
            "M13.5,0.67C13.5,0.67 14.24,3.32 14.24,5.47C14.24,7.53 12.89,9.2 10.83,9.2C8.76,9.2 7.2,7.53 7.2,5.47L7.23,5.11C5.21,7.51 4,10.62 4,14C4,18.42 7.58,22 12,22C16.42,22 20,18.42 20,14C20,8.61 17.41,3.8 13.5,0.67Z"),

        RewardEventType.BadgeUnlocked or RewardEventType.MedalUnlocked or RewardEventType.AvatarUnlocked => new(
            type == RewardEventType.MedalUnlocked ? AppStrings.HuanChuongMoi : AppStrings.HuyHieuMoi,
            ThemeTokenHelper.GetColor("AchievementLight", "AchievementDark", Color.FromArgb("#CE82FF")),
            Color.FromArgb("#A355DB"),
            Color.FromArgb("#F5E8FF"),
            Color.FromArgb("#7D32B8"),
            ComponentTone.Accent,
            "M12,17.27L18.18,21L16.54,13.97L22,9.24L14.81,8.62L12,2L9.19,8.62L2,9.24L7.45,13.97L5.82,21L12,17.27Z"),

        RewardEventType.GiftReceived => new(
            AppStrings.HopQuaBatNgo,
            ThemeTokenHelper.GetColor("ErrorLight", "ErrorDark", Color.FromArgb("#FF4B4B")),
            ThemeTokenHelper.GetColor("ErrorShadowLight", "ErrorShadowDark", Color.FromArgb("#EA2B2B")),
            ThemeTokenHelper.GetColor("ErrorSoftLight", "ErrorSoftDark", Color.FromArgb("#FFDFE0")),
            ThemeTokenHelper.GetColor("ErrorShadowLight", "ErrorLight", Color.FromArgb("#C81E1E")),
            ComponentTone.Success,
            "M20,6H17.82C17.93,5.69 18,5.35 18,5A3,3 0 0,0 15,2C13.95,2 13.04,2.54 12.5,3.35L12,4.02L11.5,3.34C10.96,2.54 10.05,2 9,2A3,3 0 0,0 6,5C6,5.35 6.07,5.69 6.18,6H4A2,2 0 0,0 2,8V11A2,2 0 0,0 4,13V19A2,2 0 0,0 6,21H18A2,2 0 0,0 20,19V13A2,2 0 0,0 22,11V8A2,2 0 0,0 20,6M11,19H6V13H11V19M18,19H13V13H18V19Z"),

        RewardEventType.LeagueChanged => new(
            AppStrings.ThangHangGiaiDau,
            ThemeTokenHelper.GetColor("SecondaryLight", "SecondaryDark", Color.FromArgb("#1CB0F6")),
            ThemeTokenHelper.GetColor("SecondaryShadowLight", "SecondaryShadowDark", Color.FromArgb("#1899D6")),
            ThemeTokenHelper.GetColor("SecondarySoftLight", "SecondarySoftDark", Color.FromArgb("#DDF4FF")),
            ThemeTokenHelper.GetColor("SecondaryTextLight", "SecondaryTextDark", Color.FromArgb("#06658D")),
            ComponentTone.Accent,
            "M12,1L3,5V11C3,16.55 6.84,21.74 12,23C17.16,21.74 21,16.55 21,11V5L12,1Z"),

        _ => new(
            AppStrings.VatPhamMoi,
            ThemeTokenHelper.GetColor("GoldLight", "GoldDark", Color.FromArgb("#FFC800")),
            ThemeTokenHelper.GetColor("GoldShadowLight", "GoldShadowDark", Color.FromArgb("#E5B200")),
            ThemeTokenHelper.GetColor("WarningSoftLight", "WarningSoftDark", Color.FromArgb("#FFF3DB")),
            ThemeTokenHelper.GetColor("WarningTextLight", "WarningTextDark", Color.FromArgb("#C47000")),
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
