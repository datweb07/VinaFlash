using System.ComponentModel;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;
using VinaFlash.Mobile.ViewModels;

namespace VinaFlash.Mobile.Views;

/// <summary>Trang Học: thanh trên, banner chương dính và lộ trình một dòng chảy (CollectionView ảo hóa).</summary>
public sealed class LearnPage : ContentPage, IQueryAttributable
{
    private bool _startCurrent;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        // Nút "Học để nhận..." ở trang sự kiện mở thẳng bài hiện tại
        _startCurrent |= query.TryGetValue("start", out var start) && start?.ToString() == "current";
        query.Clear();
    }

    private readonly LearnViewModel _viewModel;
    private readonly CollectionView _road;
    private readonly Image _flame = new() { WidthRequest = 24, HeightRequest = 24 };
    private readonly Label _streak = new() { VerticalOptions = LayoutOptions.Center };
    private readonly Label _coins = new() { VerticalOptions = LayoutOptions.Center };
    private readonly Label _gems = new() { VerticalOptions = LayoutOptions.Center };
    private readonly Label _chapter = new() { LineBreakMode = LineBreakMode.WordWrap, MaxLines = 2 };
    private readonly Label _chapterNumber = new();
    private readonly Border _bannerFace = new() { StrokeThickness = 0, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(16, 12) };
    private readonly Border _bannerShadow = new() { StrokeThickness = 0, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _guide = new() { Text = AppStrings.HuongDan, FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontCaption, BorderWidth = 2, CornerRadius = (int)DesignTokens.RadiusSmall, Padding = new Thickness(14, 0), HeightRequest = 40, VerticalOptions = LayoutOptions.Center };
    private readonly VfIconButton _jump;
    private readonly View _error;
    private readonly List<RoadCell> _cells = [];
    private readonly Grid? _launch;
    private static bool _launched;
    private RoadNode? _visibleUnit;
    private int _first, _last;

    public LearnPage(LearnViewModel viewModel)
    {
        BindingContext = _viewModel = viewModel;
        Title = AppStrings.TabLearn;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);
        foreach (var label in new[] { _streak, _coins, _gems }) label.SetDynamicResource(StyleProperty, "VfHeading");
        _chapterNumber.FontFamily = "NunitoExtraBold";
        _chapterNumber.FontSize = DesignTokens.FontCaption;
        _chapter.FontFamily = "NunitoExtraBold";
        _chapter.FontSize = DesignTokens.FontHeading;
        _chapterNumber.TextColor = _chapter.TextColor = ThemeTokenHelper.Get("OnColor");

        var top = new Grid
        {
            Padding = new Thickness(8, 4, 16, 4),
            ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Star), new(GridLength.Star)]
        };
        top.Add(new VfIconButton { IconSource = "ic_profile.png", Description = AppStrings.Profile, Command = Go("profile") });
        top.Add(Stat(_flame, _streak, "streak"), 1);
        top.Add(Stat(new Image { Source = "coin.png", WidthRequest = 24, HeightRequest = 24 }, _coins, "shop"), 2);
        top.Add(Stat(new Image { Source = "gem.png", WidthRequest = 24, HeightRequest = 24 }, _gems, "shop"), 3);

        // Banner chương 3D: mặt trên và bóng đổ cùng màu chương
        _bannerFace.StrokeShape = _bannerShadow.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusCard };
        var bannerText = new Grid { ColumnSpacing = 12, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        bannerText.Add(new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { _chapterNumber, _chapter } });
        _guide.BackgroundColor = ThemeTokenHelper.Get("OnColor");
        _guide.Clicked += async (_, _) => await ShowGuideAsync();
        bannerText.Add(_guide, 1);
        _bannerFace.Content = bannerText;
        var banner = new Grid { Margin = new Thickness(16, 4, 16, 4), Children = { _bannerShadow, _bannerFace } };

        _road = new CollectionView
        {
            SelectionMode = SelectionMode.None,
            ItemTemplate = new DataTemplate(() =>
            {
                var cell = new RoadCell(viewModel);
                _cells.Add(cell);
                return cell;
            }),
            Footer = new BoxView { HeightRequest = 120, Color = Colors.Transparent },
            EmptyView = new FlashyView(120, FlashyMood.Fly) { HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center }
        };
        _road.SetBinding(ItemsView.ItemsSourceProperty, nameof(LearnViewModel.Items));
        _road.Scrolled += OnScrolled;

        _jump = new VfIconButton
        {
            IconSource = "tab_learn.png",
            Description = AppStrings.VeBaiDangHoc,
            IsVisible = false,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(0, 0, 16, 120),
            Command = new Command(() => ScrollToCurrent(animate: true))
        };

        _error = new VerticalStackLayout
        {
            IsVisible = false,
            Spacing = 12,
            Padding = 32,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = AppStrings.ChuaMoDuocLoTrinh, HorizontalTextAlignment = TextAlignment.Center },
                new PrimaryButton { Text = AppStrings.ThuLai, Command = viewModel.LoadCommand }
            }
        };

        var content = new Grid();
        content.Add(_road);
        content.Add(_error);
        content.Add(new EventEntry { AsBadge = true, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(4, 8) });
        content.Add(_jump);

        var root = new Grid { RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star)] };
        root.Add(top);
        root.Add(banner, 0, 1);
        root.Add(content, 0, 2);
        var bar = new AppTabBar { ActiveTab = AppTab.Learn };
        root.Add(bar, 0, 2);
        if (!_launched)
        {
            // Nối tiếp màn khởi động của hệ thống: cùng logo, cùng chỗ, rồi tan ra để lộ trang đầu
            _launch = new Grid
            {
                BackgroundColor = ThemeTokenHelper.Get("CanvasLight"),
                InputTransparent = true,
                Children = { new Image { Source = "vinaflash_logo.png", WidthRequest = 128, HeightRequest = 128, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center } }
            };
            root.Add(_launch);
            Grid.SetRowSpan(_launch, 3);
            _launch.Loaded += async (_, _) => await LeaveSplashAsync(root);
        }

        Content = root;
        viewModel.NodeTapped += OpenSheet;

        viewModel.PropertyChanged += OnViewModelChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await ShowFirstRunAsync();
        await _viewModel.LoadCommand.ExecuteAsync(null);
        Render();
        _ = PlayUnlockAsync();
        if (!_startCurrent) return;
        _startCurrent = false;
        var node = _viewModel.Items.FirstOrDefault(i => i.Node.IsCurrent && i.Node.Kind == RoadNodeKind.Lesson)?.Node;
        if (node is not null) await Shell.Current.GoToAsync($"lessonplayer?lessonId={node.LessonId}");
    }

    private async Task LeaveSplashAsync(Grid root)
    {
        if (_launched || _launch is null) return;
        _launched = true;
        _ = Motion.Value(_launch, "zoom", 1, 1.35, MotionTokens.Launch, s => ((View)_launch.Children[0]).Scale = s, Easing.CubicIn);
        await Motion.Fade(_launch, 0, MotionTokens.Launch);
        root.Remove(_launch);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        Render();
        if (e.PropertyName == nameof(LearnViewModel.Items))
        {
            _visibleUnit = null;
            ShowChapter(_viewModel.Items.FirstOrDefault(i => i.Node.IsCurrent)?.Node ?? _viewModel.Items.FirstOrDefault()?.Node);
            // Đợi CollectionView dựng xong rồi mới cuộn tới bài hiện tại
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(250), () =>
            {
                ScrollToCurrent(animate: false);
                Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(150), () => _ = PlayUnlockAsync());
            });
        }
    }

    /// <summary>Diễn cảnh mở khóa khi trang thật sự đang ở trước mặt người học; chưa thì để dành lần quay lại.</summary>
    private async Task PlayUnlockAsync()
    {
        if (_viewModel.PendingUnlock is null || Shell.Current?.CurrentPage != this || Navigation.ModalStack.Count > 0) return;
        if (_cells.FirstOrDefault(c => c.CanUnlock && c.IsLoaded) is not { } cell) return;
        _viewModel.PendingUnlock = null;
        await cell.UnlockAsync();
    }

    private void Render()
    {
        _streak.Text = _viewModel.Streak.ToString();
        _coins.Text = _viewModel.Coins.ToString();
        _gems.Text = _viewModel.Gems.ToString();
        // Ngọn lửa xám khi hôm nay chưa học
        _flame.Source = _viewModel.StudiedToday ? "flame.png" : "flame_off.png";
        _error.IsVisible = _viewModel.IsLoadError;
    }

    private void OnScrolled(object? sender, ItemsViewScrolledEventArgs e)
    {
        (_first, _last) = (e.FirstVisibleItemIndex, e.LastVisibleItemIndex);
        if (_first >= 0 && _first < _viewModel.Items.Count) ShowChapter(_viewModel.Items[_first].Node);
        int current = _viewModel.CurrentIndex;
        _jump.IsVisible = current >= 0 && (current < _first || current > _last);
    }

    private void ShowChapter(RoadNode? node)
    {
        if (node is null || node.UnitNumber == _visibleUnit?.UnitNumber) return;
        _visibleUnit = node;
        _chapterNumber.Text = string.Format(AppStrings.ChuongFormat, node.UnitNumber);
        _chapter.Text = RoadmapBuilder.ShortTitle(node.UnitTitle);

        // Chương lẻ màu chính, chương chẵn màu phụ
        var tone = node.UnitNumber % 2 == 1 ? "Primary" : "Secondary";
        var shadow = ThemeTokenHelper.Get($"{tone}ShadowLight");
        _bannerFace.BackgroundColor = ThemeTokenHelper.Get($"{tone}Light");
        _bannerShadow.BackgroundColor = shadow;
        _guide.BorderColor = _guide.TextColor = shadow;
    }

    private void ScrollToCurrent(bool animate)
    {
        int index = _viewModel.CurrentIndex;
        if (index < 0) return;
        _road.ScrollTo(index, position: ScrollToPosition.Center, animate: animate);
        _jump.IsVisible = false;
    }

    private async Task ShowGuideAsync()
    {
        if (_visibleUnit is not { } unit) return;
        var body = string.IsNullOrWhiteSpace(unit.UnitDescription)
            ? AppStrings.HocLanLuotTungBaiDe
            : unit.UnitDescription;
        await Service<IVfDialogService>().AlertAsync(unit.UnitTitle, body);
    }

    /// <summary>Bảng đáy khi chạm một nút: bài học, ôn chương hoặc rương.</summary>
    private void OpenSheet(RoadItem item)
    {
        var node = item.Node;
        var overlays = Service<IVfOverlayService>();
        var content = new VerticalStackLayout { Spacing = 12 };
        var title = node.Kind == RoadNodeKind.Lesson ? node.Title : $"{node.Title} {node.UnitNumber}";
        var subtitle = node.Kind == RoadNodeKind.Lesson ? string.Format(AppStrings.ChuongBaiFormat, node.UnitNumber, node.Index, node.Count) : RoadmapBuilder.ShortTitle(node.UnitTitle);

        void Text(string text) => content.Add(new Label { Text = text, HorizontalTextAlignment = TextAlignment.Center });
        void Button(string text, Func<Task> action) => content.Add(new PrimaryButton
        {
            Text = text,
            Command = new Command(async () =>
            {
                await overlays.CloseSheetAsync();
                await action();
            })
        });

        if (!node.IsUnlocked)
        {
            Text(node.LockedHint ?? AppStrings.BaiNayChuaMo);
            Button(AppStrings.DaHieu2, () => Task.CompletedTask);
        }
        else if (node.Kind == RoadNodeKind.Lesson)
        {
            Text(string.Format(AppStrings.ThuongXpFormat, node.XpReward));
            Button(string.Format(AppStrings.BatDauXpFormat, node.XpReward), () => Shell.Current.GoToAsync($"lessonplayer?lessonId={node.LessonId}"));
        }
        else if (node.Kind == RoadNodeKind.Review)
        {
            Text(AppStrings.OnLaiCauHoiCuaRieng);
            Button(AppStrings.OnNgay, () => Shell.Current.GoToAsync($"practice-center?unit={node.UnitId}"));
        }
        else if (item.ChestOpened)
        {
            Text(AppStrings.BanDaNhanThuongRuongNay);
            Button(AppStrings.DaHieu2, () => Task.CompletedTask);
        }
        else
        {
            Text(AppStrings.BanDaHocXongChuongMo);
            Button(AppStrings.MoRuong, () => OpenChestAsync(node.UnitId));
        }

        _ = overlays.SheetAsync(title, subtitle, content);
    }

    private async Task OpenChestAsync(Guid unitId)
    {
        var dialogs = Service<IVfDialogService>();
        try
        {
            if (string.IsNullOrWhiteSpace(await Service<ITokenStorageService>().GetAccessTokenAsync()))
            {
                if (await dialogs.ConfirmAsync(AppStrings.DangNhapDeNhanThuong, AppStrings.XuVaKimCuongDuocLuu, AppStrings.SignIn, AppStrings.Later))
                {
                    await Shell.Current.GoToAsync("auth");
                }

                return;
            }

            if (!await Service<IChestLauncher>().OpenUnitAsync(unitId)) return;
            await Service<IHomeSnapshotService>().RefreshAsync(force: true);
            await _viewModel.LoadCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            await dialogs.AlertAsync(AppStrings.ChuaMoDuocRuong, AppStrings.KiemTraKetNoiMangRoi);
        }
    }

    private static T Service<T>() where T : notnull => IPlatformApplication.Current!.Services.GetRequiredService<T>();

    private static Command Go(string route) => new(() => _ = Shell.Current.GoToAsync(route));

    private static View Stat(Image icon, Label value, string route)
    {
        var stat = new HorizontalStackLayout { Spacing = 4, HorizontalOptions = LayoutOptions.Center, MinimumHeightRequest = 48, Children = { icon, value } };
        icon.VerticalOptions = LayoutOptions.Center;
        stat.GestureRecognizers.Add(new TapGestureRecognizer { Command = Go(route) });
        SemanticProperties.SetDescription(stat, route == "streak" ? AppStrings.ChuoiNgayHoc : AppStrings.CuaHang);
        return stat;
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
