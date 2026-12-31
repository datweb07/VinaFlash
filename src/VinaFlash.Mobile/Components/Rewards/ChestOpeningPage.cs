using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Exercises;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>Màn ăn mừng toàn màn hình, trả kết quả khi người dùng đi tiếp.</summary>
public interface ICelebration<TResult>
{
    Task<TResult> ResultTask { get; }
}

/// <summary>Vỏ của màn mở: rương nhiều màu, hoặc hộp quà bạn tặng.</summary>
/// <param name="AutoOpen">Người học đã bấm "Mở quà" ở trang trước nên hộp rơi xuống rồi tự tháo, không bắt chạm thêm lần nữa.</param>
public sealed record ChestSkin(string Palette = "", string? Title = null, string? Sender = null, AvatarConfigDto? SenderAvatar = null, bool IsGift = false, bool AutoOpen = false)
{
    /// <summary>Lúc nắp bật ra trong đoạn "open" (ClayChestMotion, tools/animation/motions/chest.py và gift.py).</summary>
    public double LidPops => IsGift ? 450 : 140;
}

/// <summary>
/// Mở rương toàn màn hình: chờ chạm, lấy đà, lắc trong lúc chờ máy chủ, bật nắp, khoe quà rồi bay về ví.
/// Trả về phần thưởng, hoặc null nếu người dùng đóng khi rương chưa mở được.
/// </summary>
public sealed class ChestOpeningPage : ContentPage, ICelebration<ChestLoot?>, IChestStage<ChestLoot>, IKeyTarget
{
    private const double ChestSize = 280;
    private const double ItemRise = 172;

    private readonly TaskCompletionSource<ChestLoot?> _result = new();
    private readonly ChestOpeningSequence<ChestLoot> _sequence;
    private readonly ISoundEffectService _sound;
    private readonly IHapticFeedbackService _haptic;
    private readonly ChestWallet? _wallet;
    private readonly CancellationTokenSource _closed = new();

    private readonly Grid _root = new();
    private readonly IVfAnimationView _motion;
    private readonly View _chest;
    private readonly GraphicsView _rays;
    private readonly ParticleView _sparks;
    private readonly ChestSkin _skin;
    private readonly Grid _stage = new() { InputTransparent = true };
    private readonly VerticalStackLayout _heading;
    private readonly View? _sender;
    private readonly Label _title;
    private readonly Label _hint;
    private readonly Button _touch;
    private readonly PrimaryButton _continue;
    private readonly OutlinedButton _later;
    private readonly List<(View View, View Icon, double X, string Image, int Amount, bool Gem)> _items = [];
    private readonly (Border Pill, Image Icon, Label Number) _coins;
    private readonly (Border Pill, Image Icon, Label Number) _gems;
    private ChestLoot? _loot;
    private double _sink;
    private double _shrink = 1;
    private bool _waiting;
    private bool _canRetry = true;

    public ChestOpeningPage(ChestSkin skin, Func<Task<ChestClaim<ChestLoot>>> claim, ISoundEffectService sound, IHapticFeedbackService haptic, ChestWallet? wallet = null)
    {
        _skin = skin;
        _sound = sound;
        _haptic = haptic;
        _wallet = wallet;
        _sequence = new ChestOpeningSequence<ChestLoot>(this, async () =>
        {
            var result = await claim();
            _canRetry = result.CanRetry;
            // Đọc kết quả ngay khi có, không bắt người dùng trình đọc màn hình chờ hoạt họa
            if (result.Reward is { } loot) Announcer.Say(string.Format(AppStrings.BanNhanDuocFormat, Describe(loot)));
            return result;
        });

        this.CoverScreen();
        BackgroundColor = Colors.Transparent;
        _root.BackgroundColor = ThemeTokenHelper.Get("CelebrationScrimColor");
        _root.Opacity = 0;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);

        _title = Line("VfDisplay", skin.Title ?? AppStrings.RuongThuong);
        _hint = Line("VfBody", skin.AutoOpen ? string.Empty : AppStrings.ChamRuongDeMo);
        SemanticProperties.SetHeadingLevel(_title, SemanticHeadingLevel.Level1);

        _rays = new GraphicsView { Drawable = new LightRays(), WidthRequest = 460, HeightRequest = 460, Opacity = 0 };
        _sparks = new ParticleView(new SparkBurst()) { WidthRequest = 640, HeightRequest = 640 };
        _sparks.Slowed += () => Motion.Stop(_rays, "spin");
        _motion = skin.IsGift ? new VfLottieView("gift", skin.Palette) : BigArt.Chest(skin.Palette);
        _chest = _motion.View;
        _chest.WidthRequest = _chest.HeightRequest = ChestSize;
        foreach (View layer in new View[] { _rays, _sparks, _chest })
        {
            layer.HorizontalOptions = LayoutOptions.Center;
            layer.VerticalOptions = LayoutOptions.Center;
            layer.InputTransparent = true;
            AutomationProperties.SetIsInAccessibleTree(layer, false);
        }

        // Cả màn hình là một nút: chạm đâu cũng mở, chạm lần nữa thì nhảy tới khung cuối
        _touch = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0 };
        SemanticProperties.SetDescription(_touch, $"{_title.Text}. {AppStrings.ChamRuongDeMo}");
        PressBehavior.Attach(_touch, _chest);
        _touch.Clicked += (_, _) => Safely.Run(() => _sequence.TapAsync());

        _coins = Pill(VfIcons.Coin, wallet?.Coins);
        _gems = Pill(VfIcons.Gem, wallet?.Gems);
        var bar = new HorizontalStackLayout
        {
            Spacing = DesignTokens.Space8,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Start,
            Margin = DesignTokens.Space16,
            IsVisible = wallet is not null,
            InputTransparent = true,
            Children = { _coins.Pill, _gems.Pill }
        };
        if (wallet is not null) SemanticProperties.SetDescription(bar, string.Format(AppStrings.ViCuaBanFormat, wallet.Coins, wallet.Gems));

        _heading = new VerticalStackLayout
        {
            Spacing = DesignTokens.Space8,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(DesignTokens.Space24, 88, DesignTokens.Space24, 0),
            InputTransparent = true,
            Children = { _title, _hint }
        };

        _continue = new PrimaryButton
        {
            Text = AppStrings.TiepTuc,
            IsVisible = false,
            Command = Safely.Command(async () => await CloseAsync())
        };
        _later = new OutlinedButton { Text = AppStrings.Later, IsTextOnly = true, IsOnScrim = true, IsVisible = false, Command = Safely.Command(async () => await CloseAsync()) };
        var actions = new VerticalStackLayout
        {
            MaximumWidthRequest = PageTransitions.Readable,
            VerticalOptions = LayoutOptions.End,
            Margin = new Thickness(DesignTokens.Space24, 0, DesignTokens.Space24, DesignTokens.Space32),
            Children = { _continue, _later }
        };

        foreach (View layer in new View[] { _rays, _chest, _sparks }) _stage.Add(layer);
        foreach (View layer in new View[] { _stage, _heading, bar, _touch, actions }) _root.Add(layer);
        if (skin.Sender is { } sender)
        {
            var from = Line("VfHeading", string.Format(AppStrings.QuaTuFormat, sender));
            _sender = new VerticalStackLayout
            {
                Spacing = DesignTokens.Space8,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                TranslationY = ChestSize / 2 + 56,
                Opacity = 0,
                InputTransparent = true,
                Children = { new AvatarBubble { DisplayName = sender, Avatar = skin.SenderAvatar, Size = 72 }, from }
            };
            _root.Insert(_root.IndexOf(_touch), _sender);
        }

        Content = _root;
        if (OperatingSystem.IsWindows()) _root.SizeChanged += (_, _) => FitShortWindow();
    }

    /// <summary>
    /// Cửa sổ thấp trên máy tính: đồng xu bay lên đè vào dòng chữ. Dời rương xuống giữa dòng chữ và nút,
    /// hết chỗ thì thu nhỏ. Màn hình cao thì giữ nguyên.
    /// </summary>
    private void FitShortWindow()
    {
        double height = _root.Height, width = _root.Width;
        if (height <= 0 || width <= 0) return;
        bool isShort = height < 640, isNarrow = width < 640;
        // Cửa sổ rộng thì ví nằm hẳn bên phải, tiêu đề lên sát mép trên được
        _heading.Margin = new Thickness(DesignTokens.Space24, isShort ? isNarrow ? 64 : DesignTokens.Space24 : 88, DesignTokens.Space24, 0);
        const double up = ItemRise + 46, down = 112, actions = 100, titles = 76;
        double top = _heading.Margin.Top + titles;
        _shrink = Math.Clamp((height - actions - top) / (up + down), 0.45, 1);
        _sink = Math.Max(0, top + up * _shrink - height / 2);
        _stage.Scale = _shrink;
        _stage.TranslationY = _sink;
        if (_sender is not null)
        {
            // Dưới rương không còn chỗ cho người gửi thì đứng sang trái
            bool aside = height < 740;
            _sender.TranslationX = aside ? isNarrow ? -132 : -240 : 0;
            _sender.TranslationY = _sink + (aside ? 0 : ChestSize / 2 + 56);
        }

        foreach (var item in _items)
        {
            if (item.View.AnimationIsRunning("rise")) continue;
            item.View.TranslationY = Lift(ItemRise);
            item.View.Scale = item.View.Opacity > 0 ? _shrink : item.View.Scale;
        }
    }

    /// <summary>Độ cao của một món quà so với giữa màn hình, tính cả phần rương đã dời.</summary>
    private double Lift(double rise) => _sink - rise * _shrink;

    public Task<ChestLoot?> ResultTask => _result.Task;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Safely.Run(AppearAsync);
    }

    private async Task AppearAsync()
    {
        _sound.Preload();
        await Motion.ShownAsync(_root);
        _ = Motion.Fade(_root, 1, MotionTokens.Standard);
        await _motion.ReadyAsync();
        if (_skin.IsGift && _sequence.Phase == ChestPhase.Ready)
        {
            _ = ThudAsync();
            _ = Motion.DropIn(_chest, 640, 283, _closed.Token);
            await _motion.PlayAsync("drop", _closed.Token);
        }

        if (_sequence.Phase != ChestPhase.Ready) return;
        _motion.Loop("idle_ready");
        if (_skin.AutoOpen) await _sequence.TapAsync();
    }

    /// <summary>Hộp chạm đất: một tiếng "bộp" và một nhịp rung nhẹ.</summary>
    private async Task ThudAsync()
    {
        await Motion.Delay(283, _closed.Token);
        if (_closed.IsCancellationRequested) return;
        _sound.Play(SoundEffect.WordSnap);
        _haptic.Play(HapticEffect.Tap);
    }

    // ---------------------------------------------------------------- Kịch bản

    async Task IChestStage<ChestLoot>.AnticipateAsync(CancellationToken skip)
    {
        _waiting = true;
        _later.IsVisible = false;
        Say(_skin.IsGift ? AppStrings.DangMoQua : AppStrings.DangMoRuong);
        _ = RattleAsync();
        await _motion.PlayAsync("anticipate", skip);
    }

    void IChestStage<ChestLoot>.KeepShaking() => _motion.Loop("shake_loop", rests: false);

    async Task IChestStage<ChestLoot>.OpenAsync(CancellationToken skip)
    {
        _waiting = false;
        _hint.Opacity = 0;
        _ = OpenLidAsync(skip);
        await Motion.Delay(_skin.LidPops, skip);

        // Đúng lúc nắp bật ra: tiếng, rung, tia sáng và tia lửa cùng một nhịp
        _sound.Play(SoundEffect.ChestOpen);
        _haptic.Play(HapticEffect.ChestOpen);
        _ = Motion.Fade(_rays, 1, MotionTokens.Emphasis);
        Motion.Loop(_rays, "spin", 24000, t => _rays.Rotation = 360 * t);
        if (Motion.Reduced)
        {
            // Hiện thẳng rương đã mở, chỉ mờ dần vào
            _chest.Opacity = 0;
            _ = Motion.Fade(_chest, 1);
        }
        else
        {
            _ = _sparks.PlayAsync(MotionTokens.CelebrateShort, skip);
        }

        await Motion.Delay(240, skip);
    }

    async Task IChestStage<ChestLoot>.RevealAsync(ChestLoot reward, CancellationToken skip)
    {
        _loot = reward;
        if (_sender is not null) _ = Motion.PopIn(_sender, 0.4, skip);
        AddItems(reward);
        var rising = new List<Task>();
        foreach (var item in _items)
        {
            rising.Add(RiseAsync(item.View, item.X, skip));
            await Motion.Delay(90, skip);
        }

        await Task.WhenAll(rising);
        await Motion.Delay(120, skip);
        if (_wallet is { } wallet && !Motion.Reduced)
        {
            await Task.WhenAll(_items.Where(i => i.Amount > 0).Select(i => FlyHomeAsync(i.X, i.Image, i.Amount, i.Gem, wallet, skip)));
        }
        else if (_wallet is null && !Motion.Reduced)
        {
            // Không có ví trên màn hình: quà thu nhỏ rồi biến mất, dòng chữ vẫn ghi đủ đã nhận gì
            await Task.WhenAll(_items.Select(i => Motion.RunAsync(i.View, "leave", MotionTokens.Standard, t =>
            {
                i.View.Scale = _shrink * (1 - t);
                i.View.Opacity = 1 - t;
            }, Easing.CubicIn, skip)));
        }
    }

    void IChestStage<ChestLoot>.Finish(ChestLoot reward)
    {
        if (_wallet is { } wallet)
        {
            _coins.Number.Text = (wallet.Coins + reward.Coins).ToString();
            _gems.Number.Text = (wallet.Gems + reward.Gems).ToString();
        }

        Say(string.Format(AppStrings.BanNhanDuocFormat, Describe(reward)));
        _touch.IsVisible = false;
        _continue.IsVisible = true;
        _ = Motion.PopIn(_continue, 0.9);
        if (_continue.Handler is not null) _continue.SetSemanticFocus();
    }

    async Task IChestStage<ChestLoot>.RefuseAsync(string? error)
    {
        _waiting = false;
        _sound.Play(SoundEffect.Wrong);
        _haptic.Play(HapticEffect.Error);
        string message = error ?? AppStrings.RuongDongLai;
        if (_canRetry) message = $"{message.TrimEnd('.')}. {AppStrings.ChamDeThuLai}";
        else _touch.IsVisible = false;
        Say(message);
        Announcer.Say(message);
        _later.IsVisible = true;
        await _motion.PlayAsync("refuse");
        if (_sequence.Phase == ChestPhase.Refused) _motion.Loop("idle_ready");
    }

    // ---------------------------------------------------------------- Từng phần

    private async Task OpenLidAsync(CancellationToken skip)
    {
        await _motion.PlayAsync("open", skip);
        _motion.Loop("idle_open");
    }

    /// <summary>Tiếng lắc lặp lại chừng nào còn chờ máy chủ.</summary>
    private async Task RattleAsync()
    {
        while (_waiting && !_closed.IsCancellationRequested)
        {
            _sound.Play(SoundEffect.ChestShake);
            await Task.Delay(1400);
        }
    }

    private void AddItems(ChestLoot loot)
    {
        var found = new List<(string Image, string Text, int Amount, bool Gem)>();
        if (loot.Coins > 0) found.Add((VfIcons.Coin, $"+{loot.Coins}", loot.Coins, false));
        if (loot.Gems > 0) found.Add((VfIcons.Gem, $"+{loot.Gems}", loot.Gems, true));
        if (loot.ItemName is { } name) found.Add((loot.ItemIcon ?? BigArt.UnknownItem, name, 0, false));

        for (int i = 0; i < found.Count; i++)
        {
            var (image, text, amount, gem) = found[i];
            var icon = new Image { Source = image, WidthRequest = 64, HeightRequest = 64 };
            var label = Line("VfHeading", text);
            var view = new VerticalStackLayout
            {
                Spacing = DesignTokens.Space4,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                Opacity = 0,
                InputTransparent = true,
                Children = { icon, label }
            };
            _items.Add((view, icon, (i - (found.Count - 1) / 2.0) * 104, image, amount, gem));
            _root.Insert(_root.IndexOf(_touch), view);
        }
    }

    /// <summary>Quà bay lên từ miệng rương, vượt đà rồi rơi nhẹ về chỗ, xoay lắc một chút.</summary>
    private Task RiseAsync(View item, double x, CancellationToken skip)
    {
        if (Motion.Reduced)
        {
            item.TranslationX = x;
            item.TranslationY = Lift(ItemRise);
            item.Scale = _shrink;
            return Motion.Fade(item, 1);
        }

        return Motion.RunAsync(item, "rise", 480, t =>
        {
            item.Opacity = Math.Min(1, t * 5);
            item.Scale = _shrink * Motion.Keys(t, (0, 0.3), (0.5, 1.12), (0.78, 0.96), (1, 1));
            item.TranslationX = x * Easing.CubicOut.Ease(t);
            item.TranslationY = Lift(Motion.Keys(t, (0, 10), (0.55, ItemRise + 26), (0.82, ItemRise - 6), (1, ItemRise)));
            item.Rotation = Motion.Keys(t, (0, x < 0 ? 14 : -14), (0.55, x < 0 ? -7 : 7), (1, 0));
        }, Easing.Linear, skip);
    }

    private async Task FlyHomeAsync(double x, string image, int amount, bool gem, ChestWallet wallet, CancellationToken skip)
    {
        var target = gem ? _gems : _coins;
        // Đã chạm để xem nhanh thì khỏi thả hình bay: thêm rồi gỡ ngay làm Windows bỏ vẽ luôn hình cùng tệp đang nằm trên màn hình
        if (skip.IsCancellationRequested) return;
        var steps = CoinFlight.Steps(gem ? wallet.Gems : wallet.Coins, amount);
        var (dx, dy) = OffsetFromCenter(target.Icon);
        var flights = new List<Task>();
        for (int i = 0; i < steps.Count; i++)
        {
            flights.Add(OneAsync(steps[i], i));
            await Motion.Delay(45, skip);
        }

        await Task.WhenAll(flights);

        async Task OneAsync(int walletNow, int index)
        {
            if (skip.IsCancellationRequested) return;
            var piece = new Image
            {
                Source = image, WidthRequest = 36, HeightRequest = 36, InputTransparent = true,
                HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
                TranslationX = x, TranslationY = Lift(ItemRise + 14)
            };
            AutomationProperties.SetIsInAccessibleTree(piece, false);
            _root.Insert(_root.IndexOf(_touch), piece);
            await LoadedAsync(piece, skip);
            await Motion.FlyTo(piece, dx, dy, bend: index % 2 == 0 ? 70 : 34, endScale: 0.6, milliseconds: 360, skip: skip);
            _root.Remove(piece);
            target.Number.Text = walletNow.ToString();
            if (skip.IsCancellationRequested) return;
            _sound.Play(gem ? SoundEffect.Gem : SoundEffect.Coin);
            _ = Motion.Pulse(target.Pill, 1.12);
        }
    }

    private static async Task LoadedAsync(VisualElement view, CancellationToken skip)
    {
        for (int i = 0; i < 6 && !view.IsLoaded && !skip.IsCancellationRequested; i++) await Task.Delay(8);
    }

    /// <summary>Khoảng cách từ giữa màn hình tới giữa một phần tử.</summary>
    private (double X, double Y) OffsetFromCenter(VisualElement view)
    {
        double x = view.Width / 2, y = view.Height / 2;
        for (Element? e = view; e is VisualElement v && v != _root; e = e.Parent)
        {
            x += v.X;
            y += v.Y;
        }

        return (x - _root.Width / 2, y - _root.Height / 2);
    }

    private void Say(string text)
    {
        _hint.Text = text;
        _ = Motion.Fade(_hint, 1);
    }

    private static string Describe(ChestLoot loot)
    {
        var parts = new List<string>();
        if (loot.Coins > 0) parts.Add($"{loot.Coins} xu");
        if (loot.Gems > 0) parts.Add(string.Format(AppStrings.KimCuongFormat3, loot.Gems));
        if (loot.ItemName is { } name) parts.Add(name);
        return string.Join(", ", parts);
    }

    private static Label Line(string style, string text)
    {
        var label = new Label { Text = text, HorizontalTextAlignment = TextAlignment.Center };
        label.SetDynamicResource(StyleProperty, style);
        label.TextColor = ThemeTokenHelper.Get("OnColor");
        return label;
    }

    private static (Border Pill, Image Icon, Label Number) Pill(string image, int? amount)
    {
        var icon = new Image { Source = image, WidthRequest = 24, HeightRequest = 24, VerticalOptions = LayoutOptions.Center };
        var number = Line("VfHeading", amount?.ToString() ?? string.Empty);
        number.VerticalOptions = LayoutOptions.Center;
        var pill = new Border
        {
            Content = new HorizontalStackLayout { Spacing = DesignTokens.Space8, Children = { icon, number } },
            Padding = new Thickness(DesignTokens.Space12, DesignTokens.Space8),
            BackgroundColor = ThemeTokenHelper.Get("SurfaceElevatedDark"),
            Stroke = new SolidColorBrush(ThemeTokenHelper.Get("BorderDark")),
            StrokeThickness = DesignTokens.SizeBorder,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard }
        };
        return (pill, icon, number);
    }

#if DEBUG || VF_LAB
    /// <summary>Phòng thử: tự chạm, chờ diễn xong rồi đóng.</summary>
    public async Task PlayOnceAsync()
    {
        await _motion.ReadyAsync();
        while (_skin.AutoOpen && _sequence.Phase != ChestPhase.Done) await Task.Delay(50);
        if (!_skin.AutoOpen) await _sequence.TapAsync();
        await CloseAsync();
    }
#endif

    // ---------------------------------------------------------------- Đóng

    /// <summary>Bàn phím cũng mở được rương như chạm. Hiện nút "Tiếp tục" rồi thì để Enter bấm nút đó.</summary>
    public bool OnKey(LessonKey key, bool typing)
    {
        if (key is not (LessonKey.Enter or LessonKey.Space) || _continue.IsVisible) return false;
        Safely.Run(() => _sequence.TapAsync());
        return true;
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }

    private async Task CloseAsync()
    {
        if (_closed.IsCancellationRequested) return;
        await _closed.CancelAsync();
        _waiting = false;
        try
        {
            await Motion.Fade(_root, 0, MotionTokens.Exit);
            if (AppShell.Main?.Navigation.ModalStack.Contains(this) == true) await AppShell.Main.Navigation.PopModalAsync(animated: false);
        }
        finally
        {
            _result.TrySetResult(_loot);
        }
    }
}
