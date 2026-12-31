using System.Diagnostics;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Interfaces;

namespace VinaFlash.Mobile.Components;

/// <summary>Bông đang làm gì. Mỗi việc có cử chỉ riêng.</summary>
public enum BongDoing { Idle, Listening, Thinking, Talking, Asleep }

/// <summary>
/// Bông trên màn hình: thở, chớp mắt, nghiêng đầu khi nghe, gật khi nhận câu, nhìn lên khi nghĩ, nhún và nhép miệng khi nói.
/// Đổi nét mặt bằng một cái chớp nên không bao giờ nhảy hình. Đứng yên lâu thì ngủ gật và thôi vẽ để đỡ tốn pin.
/// </summary>
public sealed class BongView : GraphicsView
{
    /// <summary>Đứng yên chừng này giây thì chán, rồi ngủ gật, rồi thôi vẽ.</summary>
#if WINDOWS
    // Màn Bông hay được để mở bên cạnh lúc làm việc khác: nửa phút không ai nói gì là thôi vẽ hẳn
    private const double BoredAfter = 14, SleepyAfter = 22, StopAfter = 28;
#else
    private const double BoredAfter = 45, SleepyAfter = 90, StopAfter = 100;
#endif

    private const double SwapSeconds = 0.2;

    private readonly BongArt _art = new();
    private readonly ITextToSpeechService? _voice = IPlatformApplication.Current?.Services.GetService<ITextToSpeechService>();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private BongFace _feeling = BongFace.Happy, _next = BongFace.Wait;
    private BongDoing _doing;
    private double _last, _faceSince, _swapAt = -1, _quietSince, _nodAt = -1, _hopAt = -1, _drawn;
    private double _mouth;
    private bool _speaking, _running;

    public BongView()
    {
        Drawable = _art;
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        this.OnDesignThemeChanged(() =>
        {
            _art.IsDark = ThemeTokenHelper.IsDark;
            Invalidate();
        });
        this.OnSpeech(part => _speaking = part is not null);
        Loaded += (_, _) => Wake();
        Unloaded += (_, _) => _running = false;
    }

    /// <summary>Độ to của giọng người học lúc đang nghe, 0 tới 1.</summary>
    public double Heard { get; set; }

    /// <summary>Đổi việc. Đang nói thì giữ cảm xúc của câu vừa rồi.</summary>
    public void Do(BongDoing doing)
    {
        if (_doing == BongDoing.Listening && doing == BongDoing.Thinking) _nodAt = Now;
        _doing = doing;
        Heard = 0;
        Wake();
        Settle();
    }

    /// <summary>Cảm xúc của câu trả lời.</summary>
    public void Feel(BongFace feeling)
    {
        _feeling = feeling;
        Wake();
        if (_doing == BongDoing.Talking) Settle();
        if (feeling is BongFace.Excited or BongFace.Laugh or BongFace.Surprised) _hopAt = Now;
    }

    /// <summary>Thử một nét mặt bất kỳ, dùng khi chạm vào Bông.</summary>
    public void Show(BongFace face)
    {
        Wake();
        _hopAt = Now;
        Change(face);
    }

    public void Nod() => _nodAt = Now;

    private double Now => _clock.Elapsed.TotalSeconds;

    private void Settle() => Change(_doing switch
    {
        BongDoing.Listening => BongFace.Listen,
        BongDoing.Thinking => BongFace.Think,
        BongDoing.Talking => _feeling,
        BongDoing.Asleep => BongFace.Sleepy,
        _ => BongFace.Wait
    });

    private void Change(BongFace face)
    {
        if (face == _next) return;
        _next = face;
        if (Motion.Reduced || !IsLoaded)
        {
            Swap();
            Pose(0, 1);
            Invalidate();
            return;
        }

        // Đang giữa một cái chớp thì chỉ đổi mặt sẽ hiện ra khi mở mắt
        if (_swapAt < 0) _swapAt = Now;
    }

    private void Swap()
    {
        _art.Face = _next;
        _faceSince = Now;
        // Bắt đầu từ sau nhịp chớp mắt đầu tiên của mặt chờ
        _art.Time = 0.5;
    }

    private void Wake()
    {
        _quietSince = Now;
        if (_next is BongFace.Bored or BongFace.Sleepy && _doing == BongDoing.Idle) Settle();
        if (_running || !IsLoaded) return;
        _running = true;
        _last = Now;
        if (Motion.Reduced)
        {
            Services.Safely.Run(TalkStillAsync);
            return;
        }

        Motion.Loop(this, "bong", 60_000, _ => Frame(), laps: 0);
    }

    /// <summary>Giảm chuyển động: Bông đứng yên, chỉ miệng cử động khi đang nói để biết tiếng từ đâu ra.</summary>
    private async Task TalkStillAsync()
    {
        while (_running && IsLoaded)
        {
            if (_speaking || _art.Mouth is not null)
            {
                double? before = _art.Mouth;
                Mouth(0.05);
                if (_art.Mouth != before) Invalidate();
            }

            await Task.Delay(50);
        }

        _running = false;
    }

    private void Frame()
    {
        double now = Now, dt = Math.Clamp(now - _last, 0.001, 0.1);
        bool still = _doing is BongDoing.Idle or BongDoing.Asleep && _swapAt < 0 && !_speaking && _nodAt < 0 && _hopAt < 0;
        // Đứng yên thì 20 khung một giây là đủ mượt
        if (still && now - _drawn < 0.05) return;
        (_last, _drawn) = (now, now);
        if (_doing == BongDoing.Idle && !_speaking) Rest(now - _quietSince);
        if (_doing is BongDoing.Idle or BongDoing.Asleep && now - _quietSince > StopAfter)
        {
            _running = false;
            Motion.Stop(this, "bong", settle: false);
            return;
        }

        if (_swapAt >= 0)
        {
            double t = (now - _swapAt) / SwapSeconds;
            if (t >= 0.5 && _art.Face != _next) Swap();
            _art.Shut = t >= 1 ? 0 : (float)(1 - Math.Abs(2 * t - 1));
            if (t >= 1) _swapAt = _art.Face == _next ? -1 : now;
        }

        _art.Time += dt;
        Mouth(dt);
        Pose(now, (float)(1 - Math.Exp(-dt * 11)));
        Invalidate();
    }

    private void Rest(double quiet)
    {
        if (quiet > SleepyAfter) Change(BongFace.Sleepy);
        else if (quiet > BoredAfter) Change(BongFace.Bored);
        else if (_next is not BongFace.Wait && now() > 1.8) Settle();

        double now() => Now - _faceSince;
    }

    private void Mouth(double dt)
    {
        if (!_speaking)
        {
            // Hết tiếng là ngậm miệng ngay
            _mouth = 0;
            _art.Mouth = null;
            return;
        }

        double t = Now;
        double goal = _voice?.MouthNow ?? (0.2 + 0.7 * Math.Abs(Math.Sin(t * 9)) * (0.6 + 0.4 * Math.Sin(t * 5.3)));
        _mouth += (goal - _mouth) * (1 - Math.Exp(-dt * (goal > _mouth ? 45 : 28)));
        _art.Mouth = Math.Clamp(_mouth, 0, 1);
    }

    private void Pose(double now, float ease)
    {
        var goal = new BongPose();
        float slow = (float)Math.Sin(now * 1.6), beat = (float)Math.Sin(now * 3.2);
        switch (_doing)
        {
            case BongDoing.Listening:
                (goal.Tilt, goal.Drop) = (7 + slow, -1.5f);
                goal.Glow = 0.45f + 0.55f * (float)Heard;
                goal.LeftArm = 0.12f;
                break;
            case BongDoing.Thinking:
                (goal.Tilt, goal.LookX, goal.LookY) = (-4 + 1.5f * slow, 3 + slow, -4);
                goal.RightArm = 0.55f + 0.05f * beat;
                goal.Glow = 0.5f + 0.4f * beat;
                break;
            case BongDoing.Talking:
                (goal.Tilt, goal.LookX) = (2.6f * slow, 1.5f * slow);
                goal.Drop = -1.6f * (float)_mouth;
                goal.Bounce = 1.8f * (float)_mouth;
                goal.LeftArm = 0.22f + 0.16f * beat;
                goal.RightArm = 0.32f - 0.2f * beat;
                goal.Glow = 0.35f + 0.5f * (float)_mouth;
                if (_feeling is BongFace.Sad or BongFace.Cry) (goal.LeftArm, goal.RightArm, goal.Drop) = (0, 0, 2.5f);
                break;
            case BongDoing.Asleep:
                (goal.Tilt, goal.Drop) = (3, 3.5f + 1.2f * slow);
                break;
            default:
                goal.Drop = 0.8f * slow;
                goal.LookX = 3 * (float)(Math.Sin(now * 0.37) * Math.Abs(Math.Sin(now * 0.23)));
                goal.Glow = 0.2f;
                break;
        }

        if (Motion.Reduced) goal = new BongPose { Glow = _doing == BongDoing.Listening ? 1 : 0.2f };
        ref var pose = ref _art.Pose;
        pose.Tilt += (goal.Tilt - pose.Tilt) * ease;
        pose.Drop += (goal.Drop - pose.Drop) * ease;
        pose.LookX += (goal.LookX - pose.LookX) * ease;
        pose.LookY += (goal.LookY - pose.LookY) * ease;
        pose.Bounce += (goal.Bounce - pose.Bounce) * ease;
        pose.LeftArm += (goal.LeftArm - pose.LeftArm) * ease;
        pose.RightArm += (goal.RightArm - pose.RightArm) * ease;
        pose.Glow += (goal.Glow - pose.Glow) * ease;
        if (Motion.Reduced) return;
        // Gật hai cái, nhảy một cái: cộng thêm vào tư thế đang có
        if (Once(ref _nodAt, 0.5) is { } nod) pose.Drop = 6 * (float)Math.Abs(Math.Sin(nod * 2 * Math.PI)) * (1 - (float)nod * 0.4f);
        if (Once(ref _hopAt, 0.42) is { } hop) pose.Bounce = 11 * (float)Math.Sin(hop * Math.PI);

        double? Once(ref double since, double length)
        {
            if (since < 0) return null;
            double t = (now - since) / length;
            if (t < 1) return Math.Max(0, t);
            since = -1;
            return null;
        }
    }
}
