using VinaFlash.Application.Effects;
using VinaFlash.Application.Speaking;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Platforms.Windows.Speech;

/// <summary>Một lượt nghe: đợi app im hẳn, mở micro, tự dừng khi người học nói xong, rồi trả về chữ máy nghe ra.</summary>
internal sealed class WindowsListener(SoundGate gate)
{
    /// <summary>Loa còn ngân một chút sau khi tiếng báo hết.</summary>
    private const int Echo = 120;

    /// <summary>Dưới mức này là máy đoán bừa từ tiếng ồn.</summary>
    private const double LeastSure = 0.45;

    private const double TooQuiet = -44, TooNoisy = -38;

    /// <summary>Micro vừa mở thường trả về im lặng tuyệt đối chừng 0,3 giây. Lâu hơn mức này thì là micro đang tắt tiếng.</summary>
    private const int WarmUpFrames = 34;

    // Tiếng gõ bàn, tiếng quạt hay bị nghe thành mấy từ này
    private static readonly HashSet<string> Noises = ["the", "huh", "hm", "hmm", "uh", "um", "ah", "oh"];

    private volatile bool _finish;

    /// <summary>Người học bấm dừng: thôi nghe, chấm phần đã có.</summary>
    public void Finish() => _finish = true;

    public async Task<SpeechRecognitionResult> ListenAsync(TimeSpan limit, IReadOnlyList<string>? choices, Action<double>? onLevel, CancellationToken ct)
    {
        if (gate.IsBackground) return Stopped();
        try
        {
            // Tiếng "bắt đầu thu" phải dứt rồi mới mở micro, nếu không máy nghe luôn tiếng của chính nó
            await Task.Delay(gate.MillisecondsUntilQuiet(Environment.TickCount64), ct).ConfigureAwait(false);
            using var quiet = gate.Listen();
            await Task.Delay(Echo, ct).ConfigureAwait(false);
            return await Task.Run(() => HearAsync(limit, choices, onLevel, ct), ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return Stopped();
        }
        catch (MicException ex)
        {
            return MicAccess.Explain(ex.Problem);
        }
        catch (Exception ex)
        {
            Services.CrashReports.Save(ex, "speech");
            return new SpeechRecognitionResult(false, string.Empty, "SPEECH_SERVICE_UNAVAILABLE", AppStrings.BoNgheKhongMoDuoc);
        }
    }

    /// <summary>Im chừng này thì đóng micro và chờ bấm Gửi, không để micro mở mãi.</summary>
    private static readonly TimeSpan Restful = TimeSpan.FromSeconds(8);

    /// <summary>Nghe khi trò chuyện: chữ hiện dần. Chờ bấm Gửi, hoặc im một nhịp là xong nếu đang rảnh tay.</summary>
    public async Task<SpeechRecognitionResult> DictateAsync(Dictation how, CancellationToken ct)
    {
        if (gate.IsBackground) return Stopped();
        string shown = string.Empty;
        try
        {
            await Task.Delay(gate.MillisecondsUntilQuiet(Environment.TickCount64), ct).ConfigureAwait(false);
            using var quiet = gate.Listen();
            Services.BongTimes.Ears("quiet");
            return await Task.Run(() => WriteAsync(how, text => how.OnText?.Invoke(shown = text), ct), ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return Stopped();
        }
        catch (MicException ex)
        {
            // Rút micro giữa câu: phần đã hiện trên màn hình vẫn là của người học
            return shown.Length > 0 ? new SpeechRecognitionResult(true, shown) : MicAccess.Explain(ex.Problem);
        }
        catch (Exception ex)
        {
            Services.CrashReports.Save(ex, "speech");
            return shown.Length > 0 ? new SpeechRecognitionResult(true, shown) : new SpeechRecognitionResult(false, string.Empty, "SPEECH_SERVICE_UNAVAILABLE", AppStrings.BoNgheKhongMoDuoc);
        }
    }

    private async Task<SpeechRecognitionResult> WriteAsync(Dictation how, Action<string> show, CancellationToken ct)
    {
        // Mở micro ngay và dựng bộ nghe cùng lúc; tiếng loa còn ngân trong đoạn đầu thì bỏ đi, khỏi phải ngồi chờ
        long quiet = Environment.TickCount64 + Echo;
        var loading = Task.Run(() => VoskEars.ListenAsync(null));
        var early = new List<short[]>();
        var ends = new SpeechEndpointer(how.Limit);
        VoskTurn? turn = null;
        bool anySound = false, open = false;
        string shown = string.Empty;
        var probe = SpeechProbe.Start();
        try
        {
            Services.BongTimes.Ears("opening");
            using (var mic = Microphone.Open())
            using (ct.Register(mic.Dispose))
            {
                Services.BongTimes.Ears("opened");
                var frame = new short[Microphone.FrameSamples];
                var lastWords = TimeSpan.Zero;
                for (int n = 0; !_finish; n++)
                {
                    if (!mic.Read(frame)) throw new OperationCanceledException();
                    if (n == 0) Services.BongTimes.Ears("first frame");
                    if (Environment.TickCount64 < quiet) continue;
                    probe?.Frame(frame, ends.Elapsed);
                    double level = SpeechEndpointer.Decibels(frame);
                    anySound |= level > SpeechEndpointer.Quietest;
                    if (!anySound && n < WarmUpFrames) continue;
                    if (!open)
                    {
                        open = true;
                        how.OnOpen?.Invoke();
                    }

                    if (turn is null && loading.IsCompletedSuccessfully)
                    {
                        turn = loading.Result;
                        foreach (var kept in early) turn.Hear(kept);
                        early.Clear();
                    }

                    if (turn is null) early.Add([.. frame]);
                    else turn.Hear(frame);
                    if (turn?.TextSoFar is { Length: > 0 } text && text != shown)
                    {
                        lastWords = ends.Elapsed;
                        show(shown = text);
                    }

                    var end = ends.Push(level, Microphone.FrameLength, turn?.WordsSoFar ?? 0);
                    if (n % 2 == 0) how.OnLevel?.Invoke(SpeechEndpointer.Meter(level));
                    if (ends.Elapsed >= how.Limit || (how.UntilPause && end != ListenEnd.None)) break;
                    // Rảnh tay mà không ai nói gì: đóng micro, trang Bông tự đếm số lần im để tắt hẳn
                    if (how.UntilPause && !ends.HeardVoice && shown.Length == 0 && ends.Elapsed > Restful) break;
                    if (!how.UntilPause && ends.Elapsed - (ends.LastVoice > lastWords ? ends.LastVoice : lastWords) > Restful) break;
                }
            }

            how.OnLevel?.Invoke(0.05);
            if (turn is null)
            {
                turn = await loading.ConfigureAwait(false);
                foreach (var kept in early) turn.Hear(kept);
            }

            var heard = turn.Finish();
            ct.ThrowIfCancellationRequested();
            var result = Judge(heard, ends, anySound, chosen: false);
            // Chữ đã hiện ra thì không bao giờ lấy lại, kể cả khi máy không chắc: người học tự sửa được trước khi gửi
            if (!result.IsSuccess && !how.UntilPause && heard.Text.Length > 0) result = new SpeechRecognitionResult(true, heard.Text);
            probe?.Save(heard, ends, ListenEnd.Finished, result);
            return result;
        }
        finally
        {
            if (turn is not null) turn.Dispose();
            else _ = loading.ContinueWith(t => t.Result.Dispose(), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        }
    }

    private SpeechRecognitionResult Stopped() => new(false, string.Empty, "CANCELLED", gate.IsBackground ? AppStrings.MicroTatViThuNho : AppStrings.DaDungNghe);

    private async Task<SpeechRecognitionResult> HearAsync(TimeSpan limit, IReadOnlyList<string>? choices, Action<double>? onLevel, CancellationToken ct)
    {
        var loading = VoskEars.ListenAsync(choices);
        var early = new List<short[]>();
        var ends = new SpeechEndpointer(limit);
        var end = ListenEnd.None;
        bool anySound = false;
        VoskTurn? turn = null;
        var probe = SpeechProbe.Start();
        try
        {
            using (var mic = Microphone.Open())
            using (ct.Register(mic.Dispose))
            {
                var frame = new short[Microphone.FrameSamples];
                for (int n = 0; end == ListenEnd.None && !_finish; n++)
                {
                    if (!mic.Read(frame)) throw new OperationCanceledException();
                    probe?.Frame(frame, ends.Elapsed);
                    double level = SpeechEndpointer.Decibels(frame);
                    anySound |= level > SpeechEndpointer.Quietest;
                    // Chưa có tiếng thật thì chưa mời nói, và không lấy đoạn im này làm tiếng nền
                    if (!anySound && n < WarmUpFrames) continue;
                    // Lần đầu mô hình còn đang nạp: giữ tiếng lại rồi đưa vào sau, không mất chữ nào
                    if (turn is null && loading.IsCompletedSuccessfully)
                    {
                        turn = loading.Result;
                        foreach (var kept in early) turn.Hear(kept);
                        early.Clear();
                    }

                    if (turn is null) early.Add([.. frame]);
                    else turn.Hear(frame);
                    end = ends.Push(level, Microphone.FrameLength, turn?.WordsSoFar ?? 0);
                    if (n % 2 == 0) onLevel?.Invoke(SpeechEndpointer.Meter(level));
                }
            }

            // Micro đã đóng ở đây, phần còn lại chỉ là tính toán
            if (_finish && !ends.HeardVoice) throw new OperationCanceledException();
            onLevel?.Invoke(0.05);
            if (turn is null)
            {
                turn = await loading.ConfigureAwait(false);
                foreach (var kept in early) turn.Hear(kept);
            }

            var heard = turn.Finish();
            ct.ThrowIfCancellationRequested();
            var result = Judge(heard, ends, anySound, choices is not null);
            probe?.Save(heard, ends, end, result);
            return result;
        }
        finally
        {
            if (turn is not null) turn.Dispose();
            else _ = loading.ContinueWith(t => t.Result.Dispose(), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        }
    }

    private static SpeechRecognitionResult Judge(Heard heard, SpeechEndpointer ends, bool anySound, bool chosen)
    {
        if (heard.Text.Length > 0 && heard.Sure >= LeastSure && (chosen || !heard.Text.Split(' ').All(w => Noises.Contains(w) || w == VoskTurn.Unknown)))
            return new SpeechRecognitionResult(true, heard.Text);
        if (!anySound) return Miss("MIC_MUTED", AppStrings.MicroDangTatTieng);
        if (!ends.HeardVoice) return Miss("SPEECH_TIMEOUT", ends.Floor > TooNoisy ? AppStrings.ChoNayHoiOn : AppStrings.KhongNgheThayGiongNoiHay);
        if (ends.Floor > TooNoisy) return Miss("TOO_NOISY", AppStrings.ChoNayHoiOn);
        if (ends.Peak < TooQuiet) return Miss("TOO_QUIET", AppStrings.BanNoiHoiNho);
        return Miss("NO_MATCH", AppStrings.ChuaNgheRoCauCuaBan);

        static SpeechRecognitionResult Miss(string code, string why) => new(false, string.Empty, code, why);
    }
}
