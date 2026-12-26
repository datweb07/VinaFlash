using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Components;

public enum FlashyMood { Idle, Wave, Cheer, Celebrate, Encourage, Think, Sleep, Fly, Read, Listen, Gift, Cup, Shop, Unplugged }

/// <summary>
/// Flashy có khung xương, dùng chung cho mọi màn hình. Phản ứng xong thì tự về dáng nghỉ;
/// mọi đoạn đều bắt đầu và kết thúc ở cùng một tư thế nên chuyển trạng thái không giật.
/// </summary>
public sealed class FlashyView : ContentView
{
    // Khung vẽ rộng hơn hình để nhảy, giơ tay không bị cắt (PAD trong tools/animation/motions/flashy.py)
    private const double Art = 320, Side = 50, Top = 90, Bottom = 10;

    /// <summary>Tên không có trong bảng màu nên hiện đúng màu gốc.</summary>
    public const string PlainOutfit = "goc";

    private static readonly FlashyMood[] Reactions = [FlashyMood.Wave, FlashyMood.Cheer];

    private readonly Grid _host = new();
    private readonly string _palette;
    private readonly string _hat;
    private readonly double _size;
    private readonly Dictionary<string, VfLottieView> _layers = [];
    private FlashyMood _rest = FlashyMood.Idle;
    private int _taps;
    private int _run;

    public FlashyView(double size, FlashyMood rest = FlashyMood.Idle, string palette = "", bool canTap = false, string? hat = null)
    {
        _hat = HatPart(hat) ?? string.Empty;
        _size = size;
        _palette = palette.Length > 0 ? palette : Services.Plans.FlashyOutfit.Current;
        WidthRequest = HeightRequest = size;
        Content = _host;
        Rest(rest);
        if (!canTap)
        {
            InputTransparent = true;
            AutomationProperties.SetIsInAccessibleTree(this, false);
            return;
        }

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => React();
        GestureRecognizers.Add(tap);
        SemanticProperties.SetDescription(this, AppStrings.FlashyChaoBan);
    }

    /// <summary>Bộ phận mũ trong hình Flashy ứng với mã mũ của sự kiện hoặc tủ đồ; null nếu Flashy không có mũ đó.</summary>
    public static string? HatPart(string? code) => code switch
    {
        null => null,
        _ when code.Contains("santa", StringComparison.OrdinalIgnoreCase) => "hat_santa",
        _ when code.Contains("khan", StringComparison.OrdinalIgnoreCase) || code.Contains("tet", StringComparison.OrdinalIgnoreCase) => "hat_khan",
        _ when code.Contains("conical", StringComparison.OrdinalIgnoreCase) => "hat_conical",
        _ => null
    };

    /// <summary>Dáng nghỉ, lặp cho tới khi đổi.</summary>
    public void Rest(FlashyMood mood)
    {
        _run++;
        _rest = mood;
        Layer(mood).Loop(Segment(mood), rests: true);
    }

    /// <summary>Chờ nạp xong, để tiếng và hạt khớp với động tác.</summary>
    public Task ReadyAsync() => Layer(_rest).ReadyAsync();

    /// <summary>Diễn một lần rồi về dáng nghỉ.</summary>
    public async Task PlayAsync(FlashyMood mood, CancellationToken skip = default)
    {
        int run = ++_run;
        var layer = Layer(mood);
        // Ăn mừng là rơi từ ngoài màn hình xuống: kéo cả hình đi, vì khung vẽ không đủ cao để chứa đường rơi
        if (mood == FlashyMood.Celebrate)
        {
            await layer.ReadyAsync();
            _ = Motion.DropIn(layer, 560, 300, skip);
        }

        await layer.PlayAsync(Segment(mood), skip);
        if (run != _run) return;
        Rest(_rest);
        if (mood == FlashyMood.Celebrate) await EncoreAsync();
    }

    /// <summary>Ăn mừng xong thì thỉnh thoảng reo thêm, rồi mới thôi.</summary>
    private async Task EncoreAsync()
    {
        int run = _run;
        for (int i = 0; i < 3 && !Motion.Reduced; i++)
        {
            await Motion.Delay(2200);
            if (run != _run || !IsLoaded) return;
            await Layer(FlashyMood.Cheer).PlayAsync(Segment(FlashyMood.Cheer));
            if (run != _run) return;
            Layer(_rest).Loop(Segment(_rest), rests: true);
        }
    }

    private void React()
    {
        IPlatformApplication.Current?.Services.GetService<IHapticFeedbackService>()?.Play(HapticEffect.Select);
        _ = PlayAsync(Reactions[_taps++ % Reactions.Length]);
    }

    /// <summary>Dáng lặp được mãi, khác với phản ứng diễn một lần.</summary>
    public static bool Rests(FlashyMood mood) => mood is not (FlashyMood.Wave or FlashyMood.Cheer or FlashyMood.Celebrate or FlashyMood.Encourage);

    private static string Segment(FlashyMood mood) =>
        Rests(mood) && mood != FlashyMood.Idle ? $"idle_{mood.ToString().ToLowerInvariant()}" : mood.ToString().ToLowerInvariant();

    private static string FileOf(FlashyMood mood) => mood switch
    {
        FlashyMood.Think or FlashyMood.Sleep or FlashyMood.Fly => "flashy_more",
        FlashyMood.Read or FlashyMood.Listen or FlashyMood.Gift => "flashy_props",
        FlashyMood.Cup or FlashyMood.Shop or FlashyMood.Unplugged => "flashy_outing",
        _ => "flashy"
    };

    /// <summary>Các file hoạt họa chồng nhau; file nào cần mới nạp, đổi qua lại thì mờ chéo.</summary>
    private VfLottieView Layer(FlashyMood mood)
    {
        string wanted = FileOf(mood);
        if (!_layers.TryGetValue(wanted, out var layer)) layer = _layers[wanted] = Create(wanted);
        foreach (var other in _layers.Values.Where(l => l != layer && l.Opacity > 0))
        {
            layer.Opacity = 0;
            _ = Motion.Fade(layer, 1);
            _ = Motion.Fade(other, 0);
            Motion.Stop(other, "lottie", settle: false);
        }

        return layer;

        VfLottieView Create(string file)
        {
            double k = _size / Art;
            var view = new VfLottieView(file, _palette, _hat)
            {
                WidthRequest = (Art + 2 * Side) * k,
                HeightRequest = (Art + Top + Bottom) * k,
                Margin = new Thickness(-Side * k, -Top * k, -Side * k, -Bottom * k)
            };
            _host.Add(view);
            return view;
        }
    }
}
