using VinaFlash.Application.Avatar;
using VinaFlash.Application.Effects;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components.Avatar;

namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>Vật thể chính của một màn ăn mừng. Mỗi loại phần thưởng có hình và chuyển động riêng.</summary>
public abstract class CeremonyStage : ContentView
{
    protected const double Art = 260;

    protected CeremonyStage()
    {
        WidthRequest = HeightRequest = Art;
        HorizontalOptions = VerticalOptions = LayoutOptions.Center;
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
    }

    public abstract Task ReadyAsync();

    /// <summary>Diễn một lần rồi về dáng nghỉ. <paramref name="peak"/> được gọi đúng lúc cao trào, kể cả khi bị bỏ qua.</summary>
    public abstract Task PlayAsync(Action peak, CancellationToken skip);

    protected static async Task PeakAt(double milliseconds, Action peak, CancellationToken skip)
    {
        await Motion.Delay(milliseconds, skip);
        peak();
    }
}

/// <summary>Huy hiệu rơi xuống, xoay một vòng, vệt sáng quét qua.</summary>
public sealed class MedalStage : CeremonyStage
{
    private readonly VfLottieView _medal;

    public MedalStage(MedalTier tier) => Content = _medal = new VfLottieView("medal", tier.ToString().ToLowerInvariant());

    public override Task ReadyAsync() => _medal.ReadyAsync();

    public override async Task PlayAsync(Action peak, CancellationToken skip)
    {
        await Task.WhenAll(_medal.PlayAsync("drop", skip), Motion.DropIn(_medal, 520, 267, skip), PeakAt(267, peak, skip));
        _medal.Loop("idle");
    }
}

/// <summary>Lên hạng: cúp cũ vỡ thành mảnh sáng rồi ghép thành cúp mới. Trụ hoặc xuống hạng: cúp nhô lên nhẹ nhàng.</summary>
public sealed class CupStage : CeremonyStage
{
    private readonly IVfAnimationView? _old;
    private readonly IVfAnimationView _new;

    public CupStage(LeagueCeremonyPlan plan)
    {
        if (!plan.Celebrates)
        {
            // Trụ hoặc xuống hạng là chuyện thường: giữ cúp phẳng
            _new = new VfLottieView("cup", Palette(plan.To));
            Content = _new.View;
            return;
        }

        _new = BigArt.Cup(Palette(plan.To));
        _old = BigArt.Cup(Palette(plan.From));
        _new.View.Opacity = 0;
        Content = new Grid { Children = { _new.View, _old.View } };
        // Khung rộng hơn chỗ đặt để mảnh vỡ bay ra ngoài mà không bị cắt
        if (_new is ClayCup) Margin = new Thickness(-Art * 0.22);
        if (_new is ClayCup) WidthRequest = HeightRequest = Art * 1.44;
    }

    public override Task ReadyAsync() => Task.WhenAll(_new.ReadyAsync(), _old?.ReadyAsync() ?? Task.CompletedTask);

    public override async Task PlayAsync(Action peak, CancellationToken skip)
    {
        if (_old is { } old)
        {
            await old.PlayAsync("shatter", skip);
            // Mảnh vỡ của hai cúp nằm cùng chỗ, nên đổi cúp ở đây không thấy giật
            _new.View.Opacity = 1;
            var building = _new.PlayAsync("assemble", skip);
            old.View.Opacity = 0;
            await Task.WhenAll(building, PeakAt(367, peak, skip));
        }
        else
        {
            await Task.WhenAll(_new.PlayAsync("rise", skip), PeakAt(330, peak, skip));
        }

        _new.Loop("idle");
    }

    private static string Palette(LeagueTier tier) => tier.ToString().ToLowerInvariant();
}

/// <summary>Ngọn lửa bùng lên cho mốc chuỗi ngày.</summary>
public sealed class FlameStage : CeremonyStage
{
    private readonly IVfAnimationView _flame = BigArt.Flame();

    public FlameStage() => Content = _flame.View;

    public override Task ReadyAsync() => _flame.ReadyAsync();

    public override async Task PlayAsync(Action peak, CancellationToken skip)
    {
        await Task.WhenAll(_flame.PlayAsync("ignite", skip), PeakAt(420, peak, skip));
        _flame.Loop("idle_on");
    }
}

/// <summary>Quay hai vòng, giữa chừng đổi sang bộ đồ mới. Flashy mặc nếu có hình mũ đó, còn lại là nhân vật của người học.</summary>
public sealed class OutfitStage : CeremonyStage
{
    private readonly View _before;
    private readonly View _after;

    public OutfitStage(AvatarConfigDto? before, AvatarConfigDto? after, string? partCode)
    {
        if (FlashyView.HatPart(partCode) is not null || after is null)
        {
            _before = new FlashyView(Art * 0.8);
            _after = new FlashyView(Art * 0.8, hat: partCode);
        }
        else
        {
            _before = Portrait(before ?? after);
            _after = Portrait(after);
        }

        _after.Opacity = 0;
        foreach (var view in new[] { _before, _after }) view.HorizontalOptions = view.VerticalOptions = LayoutOptions.Center;
        Content = new Grid { Children = { _before, _after } };

        static View Portrait(AvatarConfigDto avatar) => new AvatarView(avatar, Art * 0.9);
    }

    public override Task ReadyAsync() => _after is FlashyView flashy ? flashy.ReadyAsync() : Task.CompletedTask;

    public override async Task PlayAsync(Action peak, CancellationToken skip)
    {
        if (Motion.Reduced)
        {
            Swap();
            peak();
            return;
        }

        bool swapped = false;
        await Motion.RunAsync(this, "spin", 900, t =>
        {
            // Hai vòng quanh trục dọc; đổi đồ khi đang nhìn nghiêng (3/4 vòng đầu)
            double turn = Easing.CubicInOut.Ease(t) * 2;
            ScaleX = Math.Max(0.03, Math.Abs(Math.Cos(turn * Math.PI)));
            TranslationY = Motion.Keys(t, (0, 0), (0.12, 10), (0.5, -34), (0.86, 6), (1, 0));
            if (swapped || turn < 0.5) return;
            swapped = true;
            Swap();
        }, Easing.Linear, skip);
        Swap();
        peak();
        if (_after is FlashyView flashy) await flashy.PlayAsync(FlashyMood.Cheer, skip);
        else await Motion.Pulse(_after, 1.12, MotionTokens.Emphasis);
    }

    private void Swap()
    {
        _before.Opacity = 0;
        _after.Opacity = 1;
    }
}

/// <summary>Xu, kim cương, khiên, điểm…: rơi xuống từ cỡ lớn, dằn một cái rồi lơ lửng.</summary>
public sealed class LootStage : CeremonyStage
{
    private readonly Image _icon;

    public LootStage(string image) =>
        Content = _icon = new Image { Source = image, WidthRequest = 148, HeightRequest = 148, Opacity = 0, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };

    public override Task ReadyAsync() => Task.CompletedTask;

    public override async Task PlayAsync(Action peak, CancellationToken skip)
    {
        await Task.WhenAll(PeakAt(200, peak, skip), Motion.RunAsync(_icon, "slam", 560, t =>
        {
            _icon.Opacity = Math.Min(1, t * 5);
            _icon.Scale = Motion.Keys(t, (0, 2.2), (0.36, 0.82), (0.6, 1.1), (0.8, 0.97), (1, 1));
            _icon.Rotation = Motion.Keys(t, (0, -14), (0.36, 5), (0.6, -3), (1, 0));
        }, Easing.Linear, skip));
        Motion.Loop(_icon, "float", 2600, t => _icon.TranslationY = -5 * (1 - Math.Cos(t * Math.Tau)));
    }
}

/// <summary>Dòng của tôi vượt lên đầu bảng nhỏ. Hai dòng kia chỉ là khung trống, không bịa người chơi.</summary>
public sealed class RankClimbView : Grid
{
    private const double Row = 56;

    private readonly View _mine;
    private readonly View[] _others;

    private readonly Label _rank = Text(string.Empty);
    private readonly int _final;

    public RankClimbView(int rank, string name, AvatarConfigDto? avatar)
    {
        _final = rank;
        HeightRequest = Row * 3;
        MaximumWidthRequest = 360;
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        _others = [Line(null), Line(null)];
        _mine = Line((_rank, name, avatar ?? AvatarDefaults.For(name)));
        Add(_others[0]);
        Add(_others[1]);
        Add(_mine);
        Place(0);
    }

    public Task PlayAsync(CancellationToken skip) => Motion.RunAsync(this, "climb", 640, Place, Easing.CubicInOut, skip);

    private void Place(double t)
    {
        double climbed = 2 * t;
        // Mỗi lần vượt qua một dòng thì số hạng bớt đi một
        _rank.Text = (_final + 2 - (int)Math.Round(climbed)).ToString();
        _mine.TranslationY = Row * (2 - climbed);
        // Mỗi khung trống lùi xuống đúng lúc dòng của tôi đi ngang qua
        _others[1].TranslationY = Row * (1 + Math.Clamp(climbed, 0, 1));
        _others[0].TranslationY = Row * Math.Clamp(climbed - 1, 0, 1);
        _mine.Scale = 1 + 0.05 * Math.Sin(Math.PI * t);
    }

    private static Border Line((Label Rank, string Name, AvatarConfigDto Avatar)? mine)
    {
        View content;
        if (mine is { } me)
        {
            content = new HorizontalStackLayout
            {
                Spacing = DesignTokens.Space12,
                Children = { me.Rank, new AvatarView(me.Avatar, 38) { VerticalOptions = LayoutOptions.Center }, Text(me.Name) }
            };
        }
        else
        {
            content = new BoxView
            {
                WidthRequest = 120, HeightRequest = 12, CornerRadius = DesignTokens.RadiusLabel, Color = ThemeTokenHelper.Get("BorderDark"),
                HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center
            };
        }

        return new Border
        {
            HeightRequest = Row - DesignTokens.Space8,
            VerticalOptions = LayoutOptions.Start,
            Padding = new Thickness(DesignTokens.Space16, 0),
            StrokeThickness = DesignTokens.SizeBorder,
            Stroke = new SolidColorBrush(ThemeTokenHelper.Get(mine is null ? "BorderDark" : "PrimaryLight")),
            BackgroundColor = ThemeTokenHelper.Get(mine is null ? "SurfaceElevatedDark" : "PrimarySoftDark"),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusSmall },
            Content = content
        };
    }

    private static Label Text(string text)
    {
        var label = new Label { Text = text, VerticalOptions = LayoutOptions.Center };
        label.SetDynamicResource(StyleProperty, "VfHeading");
        label.TextColor = ThemeTokenHelper.Get("OnColor");
        return label;
    }
}
