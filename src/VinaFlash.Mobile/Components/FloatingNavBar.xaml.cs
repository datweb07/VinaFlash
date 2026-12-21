using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Interfaces;

namespace VinaFlash.Mobile.Components;

public enum NavTab
{
    Learn,
    Review,
    Achievements,
    Profile
}

/// <summary>
/// Thanh điều hướng nổi dạng pill 5 nút với vết lõm cong mượt ở giữa (nút Học nổi tròn)
/// + nút thứ 5 (3 chấm •••) mở Right-Side Drawer trượt từ mép phải.
/// </summary>
public partial class FloatingNavBar : ContentView
{
    public static readonly BindableProperty ActiveTabProperty = BindableProperty.Create(
        nameof(ActiveTab), typeof(NavTab), typeof(FloatingNavBar), NavTab.Learn,
        propertyChanged: (b, _, _) => ((FloatingNavBar)b).ApplyAppearance());

    private readonly NotchedBarDrawable _drawable = new();

    public NavTab ActiveTab
    {
        get => (NavTab)GetValue(ActiveTabProperty);
        set => SetValue(ActiveTabProperty, value);
    }

    public FloatingNavBar()
    {
        InitializeComponent();
        NotchCanvas.Drawable = _drawable;
        ApplyAppearance();

        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += (_, _) => ApplyAppearance();
        }
    }

    private void ApplyAppearance()
    {
        bool isDark = ThemeTokenHelper.IsDark;
        _drawable.IsDark = isDark;
        NotchCanvas.Invalidate();

        var accent = ThemeTokenHelper.GetColor("SecondaryLight", "SecondaryDark", Color.FromArgb("#1CB0F6"));
        var accentSoft = ThemeTokenHelper.GetColor("SecondarySoftLight", "SecondarySoftDark", Color.FromArgb("#DDF4FF"));
        var onPrimary = ThemeTokenHelper.GetColor("OnNodeIcon", "OnNodeIcon", Color.FromArgb("#172B32"));
        var muted = ThemeTokenHelper.GetColor("TextSecondaryLight", "TextSecondaryDark", Color.FromArgb("#777777"));

        LearnIcon.Fill = new SolidColorBrush(onPrimary);

        ApplyTabVisual(ReviewPill, ReviewIcon, ActiveTab == NavTab.Review, accent, accentSoft, muted);
        ApplyTabVisual(AchievementsPill, AchievementsIcon, ActiveTab == NavTab.Achievements, accent, accentSoft, muted);
        ApplyTabVisual(ProfilePill, ProfileIcon, ActiveTab == NavTab.Profile, accent, accentSoft, muted);
        ApplyTabVisual(MorePill, MoreIcon, DrawerOverlay.IsVisible, accent, accentSoft, muted);

        DrawerThemeTitle.Text = isDark ? "Chuyển sang giao diện Sáng" : "Chuyển sang giao diện Tối";
    }

    private static void ApplyTabVisual(
        Border pill,
        Microsoft.Maui.Controls.Shapes.Path icon,
        bool isActive,
        Color accent,
        Color accentSoft,
        Color muted)
    {
        pill.BackgroundColor = isActive ? accentSoft : Colors.Transparent;
        icon.Fill = new SolidColorBrush(isActive ? accent : muted);
    }

    private async void OnLearnTapped(object? sender, TappedEventArgs e)
    {
        await CloseDrawerAsync();
        if (ActiveTab != NavTab.Learn)
            await Shell.Current.GoToAsync("//learn");
    }

    private async void OnReviewTapped(object? sender, TappedEventArgs e)
    {
        await CloseDrawerAsync();
        if (ActiveTab != NavTab.Review)
            await Shell.Current.GoToAsync("//review");
    }

    private async void OnAchievementsTapped(object? sender, TappedEventArgs e)
    {
        await CloseDrawerAsync();
        if (ActiveTab != NavTab.Achievements)
            await Shell.Current.GoToAsync("//achievements");
    }

    private async void OnProfileTapped(object? sender, TappedEventArgs e)
    {
        await CloseDrawerAsync();
        if (ActiveTab != NavTab.Profile)
            await Shell.Current.GoToAsync("//profile");
    }

    private async void OnMoreTapped(object? sender, TappedEventArgs e)
    {
        if (DrawerOverlay.IsVisible)
            await CloseDrawerAsync();
        else
            await OpenDrawerAsync();
    }

    private async void OnCloseDrawerTapped(object? sender, TappedEventArgs e) => await CloseDrawerAsync();

    private async Task OpenDrawerAsync()
    {
        // Mở rộng overlay toàn màn hình khi mở Drawer (bình thường chỉ chiếm 94dp đáy để không chặn trang)
        VerticalOptions = LayoutOptions.Fill;
        DrawerOverlay.IsVisible = true;
        DrawerPanel.TranslationX = 300;
        DrawerScrim.Opacity = 0;
        ApplyAppearance();

        await Task.WhenAll(
            DrawerScrim.FadeToAsync(1, 180, Easing.CubicOut),
            DrawerPanel.TranslateToAsync(0, 0, 220, Easing.CubicOut));
    }

    private async Task CloseDrawerAsync()
    {
        if (!DrawerOverlay.IsVisible) return;

        await Task.WhenAll(
            DrawerScrim.FadeToAsync(0, 150, Easing.CubicIn),
            DrawerPanel.TranslateToAsync(300, 0, 180, Easing.CubicIn));

        DrawerOverlay.IsVisible = false;
        VerticalOptions = LayoutOptions.End;
        ApplyAppearance();
    }

    private async void OnDrawerLeaderboardTapped(object? sender, TappedEventArgs e)
    {
        await CloseDrawerAsync();
        await Shell.Current.GoToAsync("leaderboard");
    }

    private async void OnDrawerPlacementTapped(object? sender, TappedEventArgs e)
    {
        await CloseDrawerAsync();
        await Shell.Current.GoToAsync("placement");
    }

    private async void OnDrawerSyncTapped(object? sender, TappedEventArgs e)
    {
        await CloseDrawerAsync();
        var syncService = Handler?.MauiContext?.Services.GetService<ISyncService>();
        if (syncService is null)
        {
            await Shell.Current.GoToAsync("//profile");
            return;
        }

        var summary = await syncService.SyncNowAsync();
        await Shell.Current.DisplayAlertAsync("Đồng bộ VinaFlash", summary.Message, "Đóng");
    }

    private async void OnDrawerToggleThemeTapped(object? sender, TappedEventArgs e)
    {
        var app = Microsoft.Maui.Controls.Application.Current;
        if (app is not null)
        {
            app.UserAppTheme = app.RequestedTheme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;
        }
        ApplyAppearance();
        await CloseDrawerAsync();
    }

    private async void OnDrawerReviewTapped(object? sender, TappedEventArgs e)
    {
        await CloseDrawerAsync();
        await Shell.Current.GoToAsync("//review");
    }

    private async void OnDrawerProfileTapped(object? sender, TappedEventArgs e)
    {
        await CloseDrawerAsync();
        await Shell.Current.GoToAsync("//profile");
    }

    /// <summary>
    /// Vẽ nền thanh điều hướng nổi dạng pill bo tròn với đường cong lõm mượt (cubic Bezier) ở giữa cho nút FAB.
    /// </summary>
    private sealed class NotchedBarDrawable : IDrawable
    {
        public bool IsDark { get; set; }

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            float w = dirtyRect.Width;
            float h = dirtyRect.Height;
            if (w <= 40 || h <= 20) return;

            canvas.SaveState();

            float r = Math.Min(30f, h / 2f);
            float cx = w / 2f;
            float notchHalf = 60f;
            float notchDepth = 39f;

            var path = new PathF();
            // Bắt đầu góc trên bên trái sau bo góc
            path.MoveTo(r, 1f);
            // Cạnh trên trái tới mép vết lõm (cách rộng khỏi nút giữa)
            path.LineTo(cx - notchHalf, 1f);
            // Đường cong S-curve mềm mại ôm thoáng quanh nút tròn giữa (~8dp khoảng hở)
            path.CurveTo(
                cx - 42f, 1f,
                cx - 35f, notchDepth,
                cx, notchDepth);
            path.CurveTo(
                cx + 35f, notchDepth,
                cx + 42f, 1f,
                cx + notchHalf, 1f);
            // Cạnh trên phải tới bo góc phải
            path.LineTo(w - r, 1f);
            // Bo góc phải trên & phải dưới
            path.CurveTo(w - 1f, 1f, w - 1f, 1f, w - 1f, r);
            path.LineTo(w - 1f, h - r);
            path.CurveTo(w - 1f, h - 1f, w - 1f, h - 1f, w - r, h - 1f);
            // Cạnh đáy
            path.LineTo(r, h - 1f);
            // Bo góc trái dưới & trái trên
            path.CurveTo(1f, h - 1f, 1f, h - 1f, 1f, h - r);
            path.LineTo(1f, r);
            path.CurveTo(1f, 1f, 1f, 1f, r, 1f);
            path.Close();

            // Nền pill bề mặt nổi (#F7F7F7 / #202F36) + viền 2dp (#E5E5E5 / #37464F) chuẩn VinaFlash
            canvas.FillColor = IsDark ? Color.FromArgb("#202F36") : Color.FromArgb("#F7F7F7");
            canvas.FillPath(path);

            canvas.StrokeColor = IsDark ? Color.FromArgb("#37464F") : Color.FromArgb("#E5E5E5");
            canvas.StrokeSize = 2f;
            canvas.DrawPath(path);

            canvas.RestoreState();
        }
    }
}
