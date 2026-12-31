using VinaFlash.Application.Characters;
using VinaFlash.Application.Interfaces;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Một bạn đồng hành: chớp mắt, thở, đổi tâm trạng, và nhép miệng đúng lúc máy đọc câu <see cref="Line"/>.
/// Máy báo được từng từ thì mỗi từ một lần mở miệng; không báo được thì miệng mấp máy cho tới khi đọc xong.
/// </summary>
public sealed class CastView : GraphicsView
{
    private const double BlinkEvery = 3800, Syllable = 190;

    public static readonly BindableProperty MemberProperty = BindableProperty.Create(nameof(Member), typeof(CastMember), typeof(CastView), null,
        propertyChanged: (b, _, value) => ((CastView)b).Wear((CastMember?)value));

    public static readonly BindableProperty LineProperty = BindableProperty.Create(nameof(Line), typeof(string), typeof(CastView), string.Empty);

    private readonly CastArt _art = new();
    private int _mood;

    public CastView()
    {
        Drawable = _art;
        InputTransparent = true;
        AnchorY = 1;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        this.OnSpeech(Follow);
        Motion.Loop(this, "blink", BlinkEvery, t =>
        {
            ScaleY = 1 + 0.018 * Math.Sin(t * 4 * Math.PI);
            float closed = t is > 0.94 and < 1 ? (float)Math.Sin((t - 0.94) / 0.06 * Math.PI) : 0;
            if (closed == _art.Blink) return;
            _art.Blink = closed;
            Invalidate();
        }, laps: Motion.Laps(BlinkEvery));
    }

    public CastView(CastMember member, double height = 120) : this()
    {
        Member = member;
        (WidthRequest, HeightRequest) = (height / 1.2, height);
    }

    public CastMember? Member { get => (CastMember?)GetValue(MemberProperty); set => SetValue(MemberProperty, value); }

    /// <summary>Câu của bạn này. Máy đọc đúng câu đó thì miệng mới cử động.</summary>
    public string? Line { get => (string?)GetValue(LineProperty); set => SetValue(LineProperty, value); }

    /// <summary>Đổi tâm trạng và giữ nguyên.</summary>
    public void Rest(CastMood mood)
    {
        _mood++;
        Show(mood);
    }

    /// <summary>Bày tỏ một lúc rồi về bình thường.</summary>
    public async Task ReactAsync(CastMood mood, double milliseconds = 1600)
    {
        int turn = ++_mood;
        Show(mood);
        if (mood == CastMood.Happy) _ = Motion.Hop(this, 10);
        await Task.Delay((int)milliseconds);
        if (turn == _mood) Show(CastMood.Idle);
    }

    /// <summary>Bản chạm vào thì nhảy lên chào.</summary>
    public static View Friendly(CastMember member, double height)
    {
        var view = new CastView(member, height);
        return VfComponent.Touchable(view, member.Name, () => _ = view.ReactAsync(CastMood.Happy));
    }

    private void Show(CastMood mood)
    {
        _art.Mood = mood;
        Invalidate();
    }

    private void Wear(CastMember? member)
    {
        if (member is null) return;
        _art.Who = member;
        Invalidate();
    }

    private void Follow(SpokenPart? part)
    {
        if (part is null || part.Text != Line?.Trim())
        {
            Motion.Stop(this, "mouth", settle: false);
            Open(0);
            return;
        }

        if (part.Length == 0) Motion.Loop(this, "mouth", Syllable * 2, t => Open(Math.Abs(Math.Sin(t * 2 * Math.PI)) * 0.8), laps: 0);
        else _ = Motion.RunAsync(this, "mouth", Math.Clamp(part.Length * 45, Syllable, 420), t => Open(Math.Sin(t * Math.PI)), Easing.Linear);
    }

    private void Open(double amount)
    {
        if (Math.Abs(_art.Mouth - amount) < 0.01) return;
        _art.Mouth = (float)amount;
        Invalidate();
    }
}
