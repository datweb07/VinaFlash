using System.ComponentModel;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Energy;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Energy;
using VinaFlash.Mobile.Services.Plans;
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
    private readonly EnergyJar _jar = new(28);
    private readonly Label _energy = new() { VerticalOptions = LayoutOptions.Center };
    private readonly View _energyStat;
    private readonly Button _energyTouch;
    private readonly Grid _stage;
    private EnergyDto? _energyNow;
    private readonly Label _chapter = new() { LineBreakMode = LineBreakMode.WordWrap, MaxLines = 2 };
    private readonly Label _chapterNumber = new();
    private readonly Border _bannerFace = new() { StrokeThickness = 0, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(16, 12) };
    private readonly Border _bannerShadow = new() { StrokeThickness = 0, Margin = new Thickness(0, 4, 0, 0) };
    private readonly Button _guide = new() { Text = AppStrings.HuongDan, FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontCaption, BorderWidth = 2, CornerRadius = (int)DesignTokens.RadiusSmall, Padding = new Thickness(14, 0), HeightRequest = 40, VerticalOptions = LayoutOptions.Center };
    private readonly Grid _jump;
    private readonly CastView _nghe = new(VinaFlash.Application.Characters.Cast.Nghe, 76);
    private readonly View _teach;
    private bool _teachOn;
    private readonly ContentView _phao = new() { HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(0, 8, 12, 0), IsVisible = false };
    private readonly Border _jumpFace;
    private readonly Microsoft.Maui.Controls.Shapes.Path _arrow = VfGlyphs.Draw(VfGlyphs.ArrowUp, 26, Colors.Transparent);
    private int _jumpSide; // -1: bài đang học ở phía trên, 1: ở phía dưới, 0: đang thấy
    private readonly View _error;
    private readonly List<RoadCell> _cells = [];
    private readonly Grid _banner;
    private readonly View _bones = PageBones.For(PageShape.Road);
    private readonly List<View> _afterLoad = []; // số liệu và huy hiệu chỉ hiện khi đã có dữ liệu, không hiện số 0 giả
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
        foreach (var label in new[] { _streak, _coins, _gems, _energy }) label.SetDynamicResource(StyleProperty, "VfHeading");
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
        top.Add(new ProfileButton());
        // Bình năng lượng chỉ có chỗ khi máy chủ đã bật; xu và kim cương chung một ô vì cùng dẫn tới cửa hàng
        var jar = new HorizontalStackLayout { Spacing = 4, HorizontalOptions = LayoutOptions.Center, MinimumHeightRequest = 48, Children = { _jar, _energy } };
        _jar.VerticalOptions = LayoutOptions.Center;
        _energyStat = VfComponent.Touchable(jar, AppStrings.NangLuong, () => Safely.Run(() => EnergySheet.ShowAsync()));
        _energyTouch = ((Grid)_energyStat).Children.OfType<Button>().First();
        _energyStat.IsVisible = false;
        top.Add(_energyStat, 1);
        top.Add(Stat(AppStrings.ChuoiNgayHoc, "streak", _flame, _streak), 2);
        top.Add(Stat(AppStrings.CuaHang, "shop", Money(VfIcons.Coin), _coins, Money(VfIcons.Gem), _gems), 3);

        foreach (var stat in top.Children.OfType<View>().Skip(1))
        {
            stat.Opacity = 0;
            _afterLoad.Add(stat);
        }

        // Banner chương 3D: mặt trên và bóng đổ cùng màu chương
        _bannerFace.StrokeShape = _bannerShadow.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusCard };
        var bannerText = new Grid { ColumnSpacing = 12, ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        bannerText.Add(new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { _chapterNumber, _chapter } });
        _guide.BackgroundColor = ThemeTokenHelper.Get("OnColor");
        _guide.Clicked += (_, _) => Safely.Run(() => ShowGuideAsync());
        bannerText.Add(_guide, 1);
        _bannerFace.Content = bannerText;
        _banner = new Grid { IsVisible = false, Margin = new Thickness(16, 4, 16, 4), Children = { _bannerShadow, _bannerFace } };

        _road = new CollectionView
        {
            SelectionMode = SelectionMode.None,
            ItemTemplate = new DataTemplate(() =>
            {
                var cell = new RoadCell(viewModel, Popup, OnPopupOpened);
                _cells.Add(cell);
                return cell;
            }),
            Footer = new BoxView { HeightRequest = 120, Color = Colors.Transparent }
        };
        _road.SetBinding(ItemsView.ItemsSourceProperty, nameof(LearnViewModel.Items));
        _road.Scrolled += OnScrolled;

        _jumpFace = new Border
        {
            WidthRequest = 52,
            HeightRequest = 52,
            StrokeThickness = 3,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusOverlay },
            Content = _arrow
        };
        _jumpFace.SetAppThemeColor(BackgroundColorProperty, ThemeTokenHelper.Get("CanvasLight"), ThemeTokenHelper.Get("SurfaceElevatedDark"));
        var jumpButton = new Button { BackgroundColor = Colors.Transparent, Command = new Command(() => ScrollToCurrent(animate: true, keys: true)) };
        SemanticProperties.SetDescription(jumpButton, AppStrings.VeBaiDangHoc);
        PressBehavior.Attach(jumpButton, _jumpFace);
        _jump = new Grid
        {
            IsVisible = false,
            WidthRequest = 56,
            HeightRequest = 56,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(0, 0, 16, 116),
            Children = { _jumpFace, jumpButton }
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
        var badge = new EventEntry { Opacity = 0, AsBadge = true, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(4, 8) };
        content.Add(badge);
        _afterLoad.Add(badge);
        content.Add(BottomFade()); // dưới nút nhảy, để nút không bị mờ
        content.Add(_jump);
        // Nghé đứng góc trái, đối diện nút về bài đang học
        _teach = VfComponent.Touchable(_nghe, AppStrings.DayNghe, () => _ = AppShell.Main.GoToAsync("teach"));
        (_teach.HorizontalOptions, _teach.VerticalOptions, _teach.IsVisible, _teach.Margin) = (LayoutOptions.Start, LayoutOptions.End, false, new Thickness(16, 0, 0, 104));
        content.Add(_teach);
        content.SizeChanged += (_, _) => PlaceNghe();
        content.Add(_phao);

        var root = new Grid { RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star)] };
        _stage = root;
        root.Add(top);
        root.Add(_banner, 0, 1);
        root.Add(content, 0, 2);
        root.Add(_bones, 0, 1);
        Grid.SetRowSpan(_bones, 2);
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
            _launch.Loaded += (_, _) => Safely.Run(() => LeaveSplashAsync(root));
        }

        Content = root;
        viewModel.PropertyChanged += OnViewModelChanged;
        Service<IEnergyClient>().Changed += (_, energy) => MainThread.BeginInvokeOnMainThread(() => ShowEnergy(energy));
    }

    private static Image Money(string icon) => new() { Source = icon, WidthRequest = 22, HeightRequest = 22 };

    private void ShowEnergy(EnergyDto energy)
    {
        _energyNow = energy;
        _energyStat.IsVisible = energy.Enabled;
        _jar.Show(energy);
        _energy.Text = energy.IsUnlimited ? string.Empty : energy.Balance.ToString();
        SemanticProperties.SetDescription(_energyTouch, energy.IsUnlimited
            ? $"{AppStrings.NangLuong}. {AppStrings.HocKhongGioiHan}"
            : string.Format(AppStrings.NangLuongDocFormat, energy.Balance, energy.Max));
    }

    /// <summary>Số trên máy hiện ngay, số của máy chủ tới sau; không ai phải chờ mạng để thấy lộ trình.</summary>
    private async Task RefreshEnergyAsync()
    {
        var client = Service<IEnergyClient>();
        ShowEnergy(await client.GetAsync());
        ShowEnergy(await client.RefreshAsync());
        await Service<PlanStore>().RefreshAsync();
    }

    /// <summary>Bài này lúc này tốn bao nhiêu; 0 thì nút không nhắc gì tới năng lượng.</summary>
    private int CostOf(RoadNode node) => _energyNow is not { Enabled: true } energy ? 0
        : EnergyMath.CostOf(energy.Rules, energy.IsUnlimited, node.IsCompleted, node.LessonId is { } lesson && energy.OpenLessonIds.Contains(lesson),
            _viewModel.Items.All(i => !i.Node.IsCompleted));

    private Task EnterAsync(Guid lessonId, VisualElement? button = null) => Service<LessonGate>().EnterAsync(lessonId, async _ =>
    {
        Service<ISoundEffectService>().Play(SoundEffect.EnergySpend);
        if (button is not null) await EnergyFlight.PlayAsync(_stage, _jar, button);
    });

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(AppearAsync);
    }

    private async Task AppearAsync()
    {
        await ShowFirstRunAsync();
        Safely.Run(ShowNgheAsync);
        Safely.Run(ShowPhaoAsync);
        await _viewModel.LoadCommand.ExecuteAsync(null);
        Render();
        _ = PlayUnlockAsync();
        Safely.Run(RefreshEnergyAsync);
        if (!_startCurrent)
        {
            if (_viewModel.Items.Any(i => i.Node.IsCompleted) && AppShell.Main?.CurrentPage == this) await EnergySheet.IntroduceAsync();
            return;
        }

        _startCurrent = false;
        var node = _viewModel.Items.FirstOrDefault(i => i.Node.IsCurrent && i.Node.Kind == RoadNodeKind.Lesson)?.Node;
        if (node?.LessonId is { } lesson) await EnterAsync(lesson);
    }

    /// <summary>Có việc thật trong ba ngày tới thì phao nằm ngay màn đầu, chạm một lần là mở.</summary>
    private async Task ShowPhaoAsync()
    {
        var events = Service<VinaFlash.Application.Learner.Events.EventService>();
        var next = Service<Services.Learner.LearnerGate>().IsOn(VinaFlash.Application.Learner.LearnerFeatures.RealEvent) ? await events.NearestAsync() : null;
        _phao.IsVisible = next is not null;
        if (next is not null)
        {
            var situation = VinaFlash.Application.Learner.Events.Situations.Find(next.Value.Situation)!;
            bool ask = VinaFlash.Application.Learner.Events.EventPlanner.DaysLeft(next.Value, events.Today) < 0;
            string text = ask ? AppStrings.TheNaoRoi : situation.Title;
            var label = new Label { Text = text, FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontBody, VerticalOptions = LayoutOptions.Center, TextColor = ThemeTokenHelper.Themed("TextPrimary") };
            var pill = new Border
            {
                Padding = new Thickness(10, 6, 14, 6), MinimumHeightRequest = 48, StrokeThickness = 2, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusOverlay },
                BackgroundColor = ThemeTokenHelper.Themed("SurfaceElevated"), Stroke = new SolidColorBrush(ThemeTokenHelper.Themed("Border")),
                Content = new HorizontalStackLayout { Spacing = 8, Children = { new Image { Source = VfIcons.Rescue, WidthRequest = 28, HeightRequest = 28, VerticalOptions = LayoutOptions.Center }, label } }
            };
            _phao.Content = VfComponent.Touchable(pill, ask ? $"{text} {situation.Title}" : string.Format(AppStrings.PhaoChoFormat, situation.Title), () => _ = AppShell.Main.GoToAsync(ask ? $"event?id={next.Key}" : $"phao?id={next.Key}"));
        }

        await MyEvents.RefreshAsync(events);
    }

    private async Task ShowNgheAsync()
    {
        var gate = Service<Services.Learner.LearnerGate>();
        _teachOn = gate.IsOn(VinaFlash.Application.Learner.LearnerFeatures.Teach);
        PlaceNghe();
        await gate.RefreshAsync();
        _teachOn = gate.IsOn(VinaFlash.Application.Learner.LearnerFeatures.Teach);
        PlaceNghe();
    }

    /// <summary>Màn thấp không đủ chỗ cho cả hai: Nghé đè lên Bác Cò trên lộ trình. Mục Dạy Nghé vẫn còn trong tab Luyện tập.</summary>
    private void PlaceNghe() => _teach.IsVisible = _teachOn && _stage.Height >= 680;

    /// <summary>Lộ trình tan dần vào nền trước khi tới thanh tab, để nút "Học" nổi không cắt ngang chữ dưới nút bài.</summary>
    private static BoxView BottomFade()
    {
        var fade = new BoxView { HeightRequest = 148, VerticalOptions = LayoutOptions.End, InputTransparent = true };
        fade.SetAppTheme<Brush>(BackgroundProperty, Gradient("CanvasLight"), Gradient("CanvasDark"));
        return fade;

        static Brush Gradient(string token)
        {
            var color = ThemeTokenHelper.Get(token);
            return new LinearGradientBrush([new(color.WithAlpha(0f), 0f), new(color, 0.34f), new(color, 1f)], new Point(0, 0), new Point(0, 1));
        }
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
        if (_viewModel.PendingUnlock is null || AppShell.Main?.CurrentPage != this || Navigation.ModalStack.Count > 0) return;
        if (_cells.FirstOrDefault(c => c.CanUnlock && c.IsLoaded) is not { } cell) return;
        _viewModel.PendingUnlock = null;
        await cell.UnlockAsync();
    }

    private void Render()
    {
        _streak.Text = _viewModel.Streak.ToString();
        _coins.Text = CompactNumber.Format(_viewModel.Coins);
        _gems.Text = CompactNumber.Format(_viewModel.Gems);
        // Ngọn lửa xám khi hôm nay chưa học
        _flame.Source = _viewModel.StudiedToday ? VfIcons.Streak : VfIcons.StreakOff;
        _error.IsVisible = _viewModel.IsLoadError;
        // Khung xương chỉ có ở lần đầu; lộ trình hiện rồi thì tải lại không che nữa
        if (_bones.Parent is Grid parent && (_viewModel.IsLoadError || _viewModel.Items.Count > 0))
        {
            parent.Remove(_bones);
            foreach (var view in _afterLoad) _ = Motion.Fade(view, 1);
        }
    }

    private void OnScrolled(object? sender, ItemsViewScrolledEventArgs e)
    {
        (_first, _last) = (e.FirstVisibleItemIndex, e.LastVisibleItemIndex);
        if (_first >= 0 && _first < _viewModel.Items.Count) ShowChapter(_viewModel.Items[_first].Node);
        int current = _viewModel.CurrentIndex;
        ShowJump(current < 0 ? 0 : current < _first ? -1 : current > _last ? 1 : 0);
    }

    /// <summary>Mũi tên chỉ về phía bài đang học, trượt vào khi đi xa và trượt ra khi đã thấy bài.</summary>
    private void ShowJump(int side)
    {
        if (side == _jumpSide) return;
        int before = _jumpSide;
        _jumpSide = side;
        double shown = before == 0 ? 0 : 1;
        if (side != 0)
        {
            double from = _arrow.Rotation, to = side < 0 ? 0 : 180;
            if (before == 0) _arrow.Rotation = to;
            else _ = Motion.Value(_arrow, "turn", from, to, MotionTokens.Standard, r => _arrow.Rotation = r, Easing.CubicInOut);
            _jump.IsVisible = true;
        }

        double target = side == 0 ? 0 : 1;
        if (target == shown) return;
        _ = SlideAsync();

        async Task SlideAsync()
        {
            await Motion.Value(_jump, "jump", shown, target, MotionTokens.Standard, v => (_jump.TranslationX, _jump.Opacity) = ((1 - v) * 88, v), Easing.CubicOut);
            if (_jumpSide == 0) _jump.IsVisible = false;
        }
    }

    private void ShowChapter(RoadNode? node)
    {
        if (node is null || node.UnitNumber == _visibleUnit?.UnitNumber) return;
        _visibleUnit = node;
        _banner.IsVisible = true;
        _chapterNumber.Text = string.Format(AppStrings.ChuongFormat, node.UnitNumber);
        _chapter.Text = RoadmapBuilder.ShortTitle(node.UnitTitle);

        // Chương lẻ màu chính, chương chẵn màu phụ
        var tone = node.UnitNumber % 2 == 1 ? "Primary" : "Secondary";
        var shadow = ThemeTokenHelper.Get($"{tone}ShadowLight");
        _bannerFace.BackgroundColor = ThemeTokenHelper.Get($"{tone}Light");
        _bannerShadow.BackgroundColor = shadow;
        _guide.BorderColor = _guide.TextColor = shadow;
        _jumpFace.Stroke = new SolidColorBrush(ThemeTokenHelper.Get($"{tone}Light"));
        _arrow.Fill = new SolidColorBrush(ThemeTokenHelper.Themed(tone == "Secondary" ? "SecondaryText" : "PrimaryShadow"));
    }

    private void ScrollToCurrent(bool animate, bool keys = false)
    {
        int index = _viewModel.CurrentIndex;
        if (index < 0) return;
        CenterOn(index, animate, keys);
        ShowJump(0);
    }

    private void CenterOn(int index, bool animate, bool keys = false)
    {
#if WINDOWS
        // Thanh tab nổi trên đáy danh sách
        Platforms.Windows.ListScroll.Center(_road, index, animate, covered: 104, keys);
#else
        _road.ScrollTo(index, position: ScrollToPosition.Center, animate: animate);
#endif
    }

    private Task ShowGuideAsync() => _visibleUnit is { } unit ? AppShell.Main.GoToAsync($"unit-guide?unit={unit.UnitId}") : Task.CompletedTask;

    /// <summary>Ruột khung nhỏ khi chạm một nút đã mở: bài học, ôn chương hoặc rương.</summary>
    private View Popup(RoadItem item)
    {
        var node = item.Node;
        var (title, detail, action, go) = ((string, string, string?, Func<Task>?))(node.Kind switch
        {
            RoadNodeKind.Lesson => (node.Title,
                $"{string.Format(AppStrings.ChuongBaiFormat, node.UnitNumber, node.Index, node.Count)}\n{string.Format(AppStrings.ThuongXpFormat, node.XpReward)}{(node.IsSkipped ? "\n" + AppStrings.BaiBoQuaVanHocDuoc : "")}",
                Priced(node.IsCompleted ? AppStrings.HocLai : AppStrings.BatDau, CostOf(node)), null),
            RoadNodeKind.Review => ($"{node.Title} {node.UnitNumber}", AppStrings.OnLaiCauHoiCuaRieng, AppStrings.OnNgay, () => AppShell.Main.GoToAsync($"practice-center?unit={node.UnitId}")),
            _ when item.ChestOpened => ($"{node.Title} {node.UnitNumber}", AppStrings.BanDaNhanThuongRuongNay, null, null),
            _ => ($"{node.Title} {node.UnitNumber}", AppStrings.BanDaHocXongChuongMo, AppStrings.MoRuong, (Func<Task>?)(() => OpenChestAsync(node.UnitId)))
        });

        var content = new VerticalStackLayout { Spacing = 8, Children = { Line(title, "VfHeading"), Line(detail, "VfCaption") } };
        if (action is not null)
        {
            var button = new PrimaryButton
            {
                Text = action,
                IsShiny = true,
                Margin = new Thickness(0, 4, 0, 0),
                Tone = node.UnitNumber % 2 == 1 ? ComponentTone.Success : ComponentTone.Accent
            };
            button.Command = Safely.Command(async () =>
            {
                // Bài học thì khung còn mở để hạt nắng có chỗ đáp, vào bài rồi mới đóng
                if (go is null && node.LessonId is { } lesson) await EnterAsync(lesson, button);
                foreach (var cell in _cells) cell.ClosePopover();
                if (go is not null) await go();
            });
            content.Add(button);
        }

        return content;

        static string Priced(string text, int cost) => cost > 0 ? string.Format(AppStrings.NutHocTonFormat, text, cost) : text;

        static Label Line(string text, string style)
        {
            var label = new Label { Text = text, HorizontalTextAlignment = TextAlignment.Center };
            label.SetDynamicResource(StyleProperty, style);
            return label;
        }
    }

    /// <summary>Nút lùi của máy đóng khung đang mở trước, chưa thoát app.</summary>
    protected override bool OnBackButtonPressed()
    {
        var open = _cells.Where(c => c.OpenItem is not null).ToList();
        foreach (var cell in open) cell.ClosePopover();
        return open.Count > 0 || base.OnBackButtonPressed();
    }

    private void OnPopupOpened(RoadCell opened)
    {
        foreach (var cell in _cells.Where(c => c != opened)) cell.ClosePopover();
        // Khung mở ở mép dưới thì kéo lên khỏi thanh tab
        int index = _viewModel.Items.ToList().IndexOf((RoadItem)opened.BindingContext);
        if (index >= _last - 2) Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(60), () => CenterOn(index, animate: true));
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
                    await AppShell.Main.GoToAsync("auth");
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

    private static Command Go(string route) => new(() => _ = AppShell.Main.GoToAsync(route));

    private static View Stat(string description, string route, params View[] parts)
    {
        var stat = new HorizontalStackLayout { Spacing = 4, HorizontalOptions = LayoutOptions.Center, MinimumHeightRequest = 48 };
        foreach (var part in parts)
        {
            part.VerticalOptions = LayoutOptions.Center;
            stat.Add(part);
        }

        return VfComponent.Touchable(stat, description, () => Go(route).Execute(null), id: $"nut_{route}");
    }

    private bool _openingFirstRun;

    /// <summary>
    /// Mở phần chào mừng cho người mới, và lời mời lưu tiến độ sau bài đầu tiên.
    /// Android có lúc dựng lại màn ngay khi mở app, khi đó trang Học cũ và mới cùng chạy tới đây: chỉ trang đang hiện
    /// được mở, không thì hai màn chào chồng lên nhau và người học phải chào lại từ đầu.
    /// </summary>
    private async Task ShowFirstRunAsync()
    {
        if (_openingFirstRun) return;
        _openingFirstRun = true;
        try
        {
            await OpenFirstRunAsync();
        }
        finally
        {
            _openingFirstRun = false;
        }
    }

    private async Task OpenFirstRunAsync()
    {
        var services = IPlatformApplication.Current!.Services;
        var preferences = services.GetRequiredService<IAppPreferencesService>();
        var stats = await services.GetRequiredService<ILocalLearningRepository>().GetProfileStatsAsync();
        var token = await services.GetRequiredService<ITokenStorageService>().GetAccessTokenAsync();
        WidgetStateBridge.UpdateWidgetSnapshot(stats.CurrentStreak, stats.TodayXp, stats.DailyGoalXp, stats.StreakValidThroughLocal);

        if (AppShell.Main.CurrentPage is { } shown && shown != this) return;
        if (FirstRunPolicy.ShouldShowOnboarding(preferences.OnboardingCompleted, !string.IsNullOrWhiteSpace(token), stats.TotalXp))
        {
            await AppShell.Main.GoToAsync("onboarding");
        }
        else if (FirstRunPolicy.ShouldShowAfterFirstLesson(preferences.PendingFirstLessonPrompt, stats.TotalXp))
        {
            await AppShell.Main.GoToAsync("onboarding?mode=after");
        }
        else if (services.GetRequiredService<Services.Learner.LearnerGate>().IsOn(VinaFlash.Application.Learner.LearnerFeatures.Comeback)
            && await services.GetRequiredService<VinaFlash.Application.Learner.Comeback.ComebackService>().ShouldWelcomeAsync())
        {
            await AppShell.Main.GoToAsync("comeback");
        }
    }
}
