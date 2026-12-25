using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>Một màn trong chuỗi kết quả bài học. Bốn nhịp: lấy đà, bùng nổ, khoe, lắng.</summary>
internal abstract class ResultSlide : ContentView
{
    protected static readonly ISoundEffectService Sound = Services.GetRequiredService<ISoundEffectService>();
    protected static readonly IHapticFeedbackService Haptic = Services.GetRequiredService<IHapticFeedbackService>();

    protected static IServiceProvider Services => IPlatformApplication.Current!.Services;

    /// <summary>Đọc ngay khi màn mở, không bắt người dùng trình đọc màn hình chờ hoạt họa.</summary>
    public abstract string Spoken { get; }

    public abstract Task PlayAsync(CancellationToken skip);

    /// <summary>Diễn xong: hiện những nút phụ (chia sẻ, chạm rương).</summary>
    public virtual void Settle()
    {
    }

    /// <summary>Tiếng của phần đã bị bỏ qua thì thôi, khỏi dồn cục.</summary>
    protected static void Play(SoundEffect effect, CancellationToken skip)
    {
        if (!skip.IsCancellationRequested) Sound.Play(effect);
    }

    protected static Label Text(string text, string style, string color = "TextPrimary")
    {
        var label = new Label { Text = text, HorizontalTextAlignment = TextAlignment.Center, TextColor = ThemeTokenHelper.Themed(color) };
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }

    protected static VerticalStackLayout Column(params View[] children)
    {
        var column = new VerticalStackLayout { Spacing = DesignTokens.Space16, Padding = DesignTokens.Space24, VerticalOptions = LayoutOptions.Center };
        foreach (var child in children) column.Add(child);
        return column;
    }
}

/// <summary>Màn 1: Flashy nhảy vào giữa pháo giấy, ba ô lần lượt lật, xu hiện khi máy chủ đã xác nhận.</summary>
internal sealed class SummarySlide : ResultSlide
{
    private const double Land = 300; // Flashy chạm đất ở khung 18 của đoạn "celebrate"

    private readonly FlashyView _flashy = new(168);
    private readonly GraphicsView _rays = new() { Drawable = new LightRays(), WidthRequest = 320, HeightRequest = 320, Margin = new Thickness(-76), Opacity = 0, InputTransparent = true };
    private readonly ParticleView _confetti = new(new ConfettiCannon());
    private readonly Label _title;
    private readonly Label _status = Text(string.Empty, "VfCaption", "TextSecondary");
    private readonly (Border Card, Label Value) _xp = Tile(AppStrings.XpNhanDuoc, ComponentTone.Warning);
    private readonly (Border Card, Label Value) _accuracy = Tile(AppStrings.DoChinhXac, ComponentTone.Success);
    private readonly (Border Card, Label Value) _time = Tile(AppStrings.ThoiGian, ComponentTone.Accent);
    private readonly HorizontalStackLayout _loot = new() { Spacing = DesignTokens.Space24, HorizontalOptions = LayoutOptions.Center, MinimumHeightRequest = 32 };
    private SummaryScreen _screen;

    public SummarySlide(SummaryScreen screen, string lessonTitle, View? extra)
    {
        _screen = screen;
        _title = Text(screen.IsPerfect ? AppStrings.HoanHao : AppStrings.XongBai, "VfDisplay");
        SemanticProperties.SetHeadingLevel(_title, SemanticHeadingLevel.Level1);

        var tiles = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star), new(GridLength.Star)], ColumnSpacing = DesignTokens.Space8 };
        tiles.Add(_xp.Card);
        tiles.Add(_accuracy.Card, 1);
        tiles.Add(_time.Card, 2);

        var hero = new Grid { HorizontalOptions = LayoutOptions.Center, Children = { _rays, _flashy } };
        var column = Column(hero, _title, Text(lessonTitle, "VfBody", "TextSecondary"), tiles, _loot, _status);
        if (extra is not null) column.Add(extra);
        Content = new Grid
        {
            Children =
            {
                new ScrollView { Content = new Grid { Children = { column } }, VerticalScrollBarVisibility = ScrollBarVisibility.Never },
                _confetti
            }
        };
        ShowStatus();
    }

    public override string Spoken =>
        $"{_title.Text} {string.Format(AppStrings.KetQuaBaiFormat, _screen.Xp, Math.Round(_screen.AccuracyPercent), Clock(_screen.Seconds))}";

    public override async Task PlayAsync(CancellationToken skip)
    {
        _title.Opacity = 0;
        foreach (var tile in new[] { _xp, _accuracy, _time }) tile.Card.Opacity = 0;

        _flashy.Opacity = 0;
        await _flashy.ReadyAsync();
        _flashy.Opacity = 1;
        Sound.Play(SoundEffect.LessonDone);
        _ = _flashy.PlayAsync(FlashyMood.Celebrate, skip);
        await Motion.Delay(Land, skip);
        Haptic.Play(HapticEffect.Milestone);
        if (!Motion.Reduced)
        {
            _ = _confetti.PlayAsync(1600, skip);
        }

        _ = Motion.PopIn(_title, skip: skip);
        if (_screen.IsPerfect)
        {
            _ = Motion.Fade(_rays, 1, MotionTokens.Emphasis);
            Motion.Loop(_rays, "spin", 24000, t => _rays.Rotation = 360 * t);
        }

        await Motion.Delay(180, skip);
        var tiles = new List<Task>();
        foreach (var (tile, value, format) in new (Border, (Label Label, int Target), Func<int, string>)[]
        {
            (_xp.Card, (_xp.Value, _screen.Xp), v => $"+{v}"),
            (_accuracy.Card, (_accuracy.Value, (int)Math.Round(_screen.AccuracyPercent)), v => $"{v}%"),
            (_time.Card, (_time.Value, _screen.Seconds), Clock)
        })
        {
            tiles.Add(FlipInAsync(tile, value.Label, value.Target, format, skip));
            await Motion.Delay(140, skip);
        }

        await Task.WhenAll(tiles);
        if (_screen.IsPerfect)
        {
            Play(SoundEffect.LessonPerfect, skip);
            _ = Motion.Pulse(_accuracy.Card, 1.1);
        }
    }

    /// <summary>Máy chủ đã trả lời: XP chính thức, rồi xu và kim cương bật ra.</summary>
    public async Task RefineAsync(SummaryScreen screen, CancellationToken skip)
    {
        int old = _screen.Xp;
        _screen = screen;
        ShowStatus();
        if (old != screen.Xp) _ = Motion.CountUp(_xp.Value, old, screen.Xp, v => $"+{v}", skip: skip);
        if (screen.Coins + screen.Gems == 0) return;

        SemanticScreenReader.Default.Announce(string.Format(AppStrings.XuKimCuongFormat, screen.Coins, screen.Gems));
        Play(screen.Coins > 0 ? SoundEffect.Coin : SoundEffect.Gem, skip);
        var pops = new List<Task>();
        foreach (var (icon, amount) in new[] { (VfIcons.Coin, screen.Coins), (VfIcons.Gem, screen.Gems) })
        {
            if (amount <= 0) continue;
            var label = Text($"+{amount}", "VfHeading");
            label.VerticalOptions = LayoutOptions.Center;
            var item = new HorizontalStackLayout
            {
                Spacing = DesignTokens.Space8,
                Children = { new Image { Source = icon, WidthRequest = 32, HeightRequest = 32 }, label }
            };
            _loot.Add(item);
            pops.Add(Motion.PopIn(item, skip: skip));
        }

        await Task.WhenAll(pops);
    }

    private void ShowStatus() => _status.Text = _screen.IsProvisional ? AppStrings.DaLuuTrenMaySeDong : AppStrings.DaDongBo;

    private static async Task FlipInAsync(Border tile, Label value, int target, Func<int, string> format, CancellationToken skip)
    {
        value.Text = format(0);
        if (Motion.Reduced || skip.IsCancellationRequested)
        {
            value.Text = format(target);
            await Motion.Fade(tile, 1);
            return;
        }

        await Motion.RunAsync(tile, "flip", MotionTokens.Standard, t =>
        {
            tile.Opacity = Math.Min(1, t * 2);
            tile.RotationY = -90 * (1 - Motion.Overshoot.Ease(t));
        }, Easing.Linear, skip);
        int ticks = 0;
        await Motion.CountUp(value, 0, target, format, tick: () => { if (ticks++ % 3 == 0) Play(SoundEffect.CountTick, skip); }, skip: skip);
    }

    private static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    private static (Border Card, Label Value) Tile(string title, ComponentTone tone)
    {
        var (soft, strong, border) = ThemeTokenHelper.GetTonePalette(tone);
        var value = Text(string.Empty, "VfTitle");
        value.TextColor = strong;
        var caption = Text(title, "VfCaption");
        var card = new Border
        {
            BackgroundColor = soft,
            Stroke = new SolidColorBrush(border),
            StrokeThickness = DesignTokens.SizeBorder,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard },
            Padding = new Thickness(DesignTokens.Space4, DesignTokens.Space12),
            Content = new VerticalStackLayout { Spacing = DesignTokens.Space4, Children = { value, caption } }
        };
        return (card, value);
    }
}

/// <summary>Màn 2: lửa xám bùng cháy, số cũ trượt lên, số mới đập xuống, ô hôm nay đóng dấu lửa.</summary>
internal sealed class StreakSlide : ResultSlide
{
    private const double Ignites = 500; // khung 30 của đoạn "ignite"
    private const double Shatters = 1033; // khung 62 của đoạn "thaw"

    private readonly StreakScreen _screen;
    private readonly VfLottieView _flame = new("flame") { WidthRequest = 230, HeightRequest = 230 };
    private readonly Label _old;
    private readonly Label _number;
    private readonly Label _title;
    private readonly Grid _week;
    private readonly FlashyView? _hero;
    private readonly OutlinedButton _share;
    private View? _stamp;

    public StreakSlide(StreakScreen screen)
    {
        _screen = screen;
        _flame.HorizontalOptions = LayoutOptions.Center;
        _flame.AnchorY = 0.8; // lớn lên từ chân lửa, không đè xuống con số
        _old = Number(screen.From);
        _number = Number(screen.To);
        _number.Opacity = 0;
        _title = Text(screen.FreezeUsed ? AppStrings.KhienDaGiuChuoi : AppStrings.ChuoiThemMotNgay, "VfTitle");
        SemanticProperties.SetHeadingLevel(_title, SemanticHeadingLevel.Level1);
        _week = Week(screen.Week);

        var stage = new Grid { HeightRequest = 230, Children = { _flame } };
        if (screen.Milestone is { } days)
        {
            _hero = new FlashyView(136, palette: StreakOutfit.For(days))
            {
                Opacity = 0, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.End
            };
            stage.Add(_hero);
        }

        _share = new OutlinedButton
        {
            Text = AppStrings.ChiaSe, Tone = ComponentTone.Accent, IsVisible = screen.Milestone is not null,
            Opacity = 0, InputTransparent = true, HorizontalOptions = LayoutOptions.Center
        };
        _share.Command = Safely.Command(async () => await StreakShareCard.ShareAsync(screen.To));
        Content = Column(stage, new Grid { HeightRequest = 72, Children = { _old, _number } }, _title, _week, _share);
        _flame.Hold(screen.FreezeUsed ? "thaw" : "idle_off");
    }

    public override string Spoken => _screen.Milestone is { } days
        ? string.Format(AppStrings.MocNgayFormat, days)
        : $"{_title.Text}. {string.Format(AppStrings.ChuoiNgayFormat, _screen.To)}";

    public override async Task PlayAsync(CancellationToken skip)
    {
        _title.Opacity = 0;
        await _flame.ReadyAsync();
        _ = BurnAsync(skip);
        await Motion.Delay(_screen.FreezeUsed ? Shatters : Ignites, skip);

        Sound.Play(SoundEffect.StreakIgnite);
        Haptic.Play(HapticEffect.Milestone);
        _ = Motion.RunAsync(_old, "leave", MotionTokens.Standard, t =>
        {
            _old.TranslationY = -44 * t;
            _old.Opacity = 1 - t;
        }, skip: skip);
        await Motion.Delay(80, skip);
        _ = Motion.PopIn(_title, 0.9, skip);
        await SlamAsync(skip);
        if (_stamp is not null)
        {
            Haptic.Play(HapticEffect.Select);
            await StampAsync(_stamp, skip);
        }

        if (_hero is null || _screen.Milestone is not { } days) return;
        await Motion.Delay(200, skip);
        _title.Text = string.Format(AppStrings.MocNgayFormat, days);
        Play(SoundEffect.StreakMilestone, skip);
        _ = Motion.Value(_flame, "grow", 1, 1.55, MotionTokens.Emphasis, v => _flame.Scale = v, Motion.Overshoot);
        await Motion.PopIn(_hero, 0.3, skip);
        Haptic.Play(HapticEffect.Milestone);
        _ = _hero.PlayAsync(FlashyMood.Cheer, skip);
        await Motion.Delay(200, skip);
    }

    public override void Settle()
    {
        // Chỗ của nút đã chừa sẵn nên hiện ra không làm nhảy bố cục
        _share.InputTransparent = false;
        _ = Motion.Fade(_share, 1);
    }

    private async Task BurnAsync(CancellationToken skip)
    {
        await _flame.PlayAsync(_screen.FreezeUsed ? "thaw" : "ignite", skip);
        _flame.Loop("idle_on");
    }

    /// <summary>Số mới rơi xuống từ cỡ lớn, dằn một cái rồi về đúng cỡ.</summary>
    private Task SlamAsync(CancellationToken skip)
    {
        if (Motion.Reduced) return Motion.Fade(_number, 1);
        return Motion.RunAsync(_number, "slam", MotionTokens.Emphasis, t =>
        {
            _number.Opacity = Math.Min(1, t * 4);
            _number.Scale = Motion.Keys(t, (0, 2.6), (0.45, 0.86), (0.7, 1.08), (1, 1));
            _number.TranslationY = Motion.Keys(t, (0, -70), (0.45, 4), (0.7, 0), (1, 0));
        }, Easing.Linear, skip);
    }

    private static Task StampAsync(View stamp, CancellationToken skip)
    {
        if (Motion.Reduced) return Motion.Fade(stamp, 1);
        return Motion.RunAsync(stamp, "stamp", MotionTokens.Standard, t =>
        {
            stamp.Opacity = Math.Min(1, t * 3);
            stamp.Scale = Motion.Keys(t, (0, 2.2), (0.6, 0.85), (1, 1));
        }, Easing.Linear, skip);
    }

    private static Label Number(int value)
    {
        var label = Text(value.ToString(), "VfDisplay", "Warning");
        label.FontSize = DesignTokens.FontDisplay * 2;
        label.LineBreakMode = LineBreakMode.NoWrap;
        label.VerticalOptions = LayoutOptions.Center;
        return label;
    }

    private Grid Week(IReadOnlyList<ResultDay> days)
    {
        var names = AppStrings.ThuTuChuHai.Split(',');
        var row = new Grid { HorizontalOptions = LayoutOptions.Center, ColumnSpacing = DesignTokens.Space8 };
        for (int i = 0; i < days.Count; i++)
        {
            var day = days[i];
            row.ColumnDefinitions.Add(new(GridLength.Auto));
            var cell = new Grid { WidthRequest = 34, HeightRequest = 34 };
            cell.Add(new Border
            {
                StrokeThickness = DesignTokens.SizeBorder,
                Stroke = new SolidColorBrush(ThemeTokenHelper.Themed(day.IsToday ? "Warning" : "Border")),
                BackgroundColor = ThemeTokenHelper.Themed(day.Studied ? "WarningSoft" : "SurfaceElevated"),
                StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusRound }
            });
            if (day.Studied || day.Frozen)
            {
                var icon = new Image { Source = day.Frozen ? VfIcons.StreakFreeze : VfIcons.Streak, WidthRequest = 22, HeightRequest = 22 };
                if (day.IsToday)
                {
                    icon.Opacity = 0;
                    _stamp = icon;
                }

                cell.Add(icon);
            }

            var name = Text(names[i], "VfCaption", day.IsToday ? "TextPrimary" : "TextSecondary");
            var column = new VerticalStackLayout { Spacing = DesignTokens.Space4, Children = { name, cell } };
            SemanticProperties.SetDescription(column, $"{names[i]}, {(day.Frozen ? AppStrings.DuocKhienGiu : day.Studied ? AppStrings.DaHocNgay : AppStrings.ChuaHocNgay)}");
            row.Add(column, i);
        }

        return row;
    }
}

/// <summary>Màn 3: thanh nhiệm vụ chạy từ giá trị cũ sang mới; đủ thì rương nhảy lên, mở được ngay tại chỗ.</summary>
internal sealed class QuestSlide : ResultSlide
{
    private readonly QuestScreen _screen;
    private readonly List<(QuestStep Step, ProgressWithChest Row, Border Card)> _rows = [];
    private readonly Label _hint = Text(string.Empty, "VfCaption", "TextSecondary");

    public QuestSlide(QuestScreen screen)
    {
        _screen = screen;
        var title = Text(AppStrings.NhiemVuTienThem, "VfDisplay");
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level1);
        var column = Column(new FlashyView(120, FlashyMood.Gift) { HorizontalOptions = LayoutOptions.Center }, title);
        foreach (var step in screen.Steps)
        {
            var row = new ProgressWithChest
            {
                Title = step.Title ?? AppStrings.MucTieuNgay,
                Current = step.From,
                Target = step.Target,
                HasChest = step.QuestId is not null
            };
            if (step is { CanClaim: true, QuestId: { } id })
            {
                row.Command = Safely.Command(async () =>
                {
                    if (await Services.GetRequiredService<IChestLauncher>().OpenQuestAsync(id)) row.IsClaimed = true;
                });
            }

            var card = new Border
            {
                Content = row,
                Padding = DesignTokens.Space16,
                BackgroundColor = ThemeTokenHelper.Themed("Canvas"),
                Stroke = new SolidColorBrush(ThemeTokenHelper.Themed("Border")),
                StrokeThickness = DesignTokens.SizeBorder,
                StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard }
            };
            _rows.Add((step, row, card));
            column.Add(card);
        }

        var done = screen.Steps.Where(s => s.JustCompleted && s.QuestId is not null).ToList();
        if (done.Count > 0) _hint.Text = done.Any(s => s.CanClaim) ? AppStrings.ChamRuongNhanThuong : AppStrings.RuongChoONhiemVu;
        _hint.Opacity = 0;
        column.Add(_hint);
        Content = column;
    }

    public override string Spoken =>
        $"{AppStrings.NhiemVuTienThem}. {string.Join(". ", _screen.Steps.Select(s => string.Format(AppStrings.TrenFormat, s.Title ?? AppStrings.MucTieuNgay, s.To, s.Target)))}";

    public override async Task PlayAsync(CancellationToken skip)
    {
        await Motion.StaggerIn(_rows.Select(r => r.Card), skip: skip);
        foreach (var (step, row, card) in _rows)
        {
            row.Current = step.To;
            await Motion.Delay(step.JustCompleted ? MotionTokens.Progress : MotionTokens.Standard, skip);
            if (!step.JustCompleted) continue;
            Play(step.QuestId is null ? SoundEffect.LessonPerfect : SoundEffect.Badge, skip);
            Haptic.Play(HapticEffect.Milestone);
            _ = Motion.Pulse(card, 1.05, MotionTokens.Emphasis);
        }
    }

    public override void Settle()
    {
        _ = Motion.Fade(_hint, 1);
    }
}

/// <summary>Màn 4: mọi huy hiệu và vật phẩm sự kiện của bài này, gộp trong một màn.</summary>
internal sealed class HonorSlide : ResultSlide
{
    private readonly HonorScreen _screen;
    private readonly FlashyView _flashy = new(130) { HorizontalOptions = LayoutOptions.Center };
    private readonly List<View> _items = [];
    private readonly List<VfLottieView> _medals = [];
    private readonly string _title;

    public HonorSlide(HonorScreen screen)
    {
        _screen = screen;
        _title = screen.Badges.Count > 0 ? AppStrings.BanVuaNhanHuyHieu : screen.Event!.Name;
        var title = Text(_title, "VfDisplay");
        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level1);
        var column = Column(_flashy, title);
        foreach (var badge in screen.Badges.Take(3))
        {
            var medal = new VfLottieView("medal", "gold") { WidthRequest = 104, HeightRequest = 104, HorizontalOptions = LayoutOptions.Center };
            _medals.Add(medal);
            Add(medal, badge.Title, badge.Description);
        }


        if (screen.Event is { } ev) Add(new Image { Source = VfIcons.EventToken, WidthRequest = 72, HeightRequest = 72, HorizontalOptions = LayoutOptions.Center }, $"+{ev.Earned} {ev.Currency}", screen.Badges.Count > 0 ? ev.Name : string.Empty);
        Content = column;

        void Add(View art, string heading, string body)
        {
            var item = new VerticalStackLayout
            {
                Spacing = DesignTokens.Space4, Opacity = 0,
                Children = { art, Text(heading, "VfHeading") }
            };
            if (body.Length > 0) item.Add(Text(body, "VfBody", "TextSecondary"));
            _items.Add(item);
            column.Add(item);
        }
    }

    public override string Spoken => string.Join(". ",
        new[] { _title }.Concat(_screen.Badges.Select(b => b.Title)).Concat(_screen.Event is { } ev ? [$"+{ev.Earned} {ev.Currency}"] : []));

    public override async Task PlayAsync(CancellationToken skip)
    {
        _ = _flashy.PlayAsync(FlashyMood.Cheer, skip);
        await Motion.Delay(MotionTokens.Standard, skip);
        Sound.Play(_screen.Badges.Count > 0 ? SoundEffect.Badge : SoundEffect.EventLight);
        Haptic.Play(HapticEffect.Milestone);
        for (int i = 0; i < _items.Count; i++)
        {
            if (i < _medals.Count) _ = DropAsync(_medals[i], skip);
            _ = Motion.PopIn(_items[i], 0.4, skip);
            await Motion.Delay(160, skip);
        }

        await Motion.Delay(MotionTokens.Emphasis, skip);
    }

    private static async Task DropAsync(VfLottieView medal, CancellationToken skip)
    {
        await medal.PlayAsync("drop", skip);
        medal.Loop("idle");
    }
}
