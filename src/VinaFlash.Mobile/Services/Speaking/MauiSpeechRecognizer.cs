using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Speaking;

namespace VinaFlash.Mobile.Services.Speaking;

/// <summary>
/// Triển khai <see cref="ISpeechRecognizer"/> theo Phương án (a):
/// - Android: sử dụng Android.Speech.SpeechRecognizer sẵn có (miễn phí, xin quyền micro có giải thích trước).
/// - iPhone, iPad, Mac: bộ nhận dạng của Apple, ưu tiên xử lý ngay trên máy.
/// - Windows: Vosk chạy ngay trong máy, không cần mạng (Platforms/Windows/Speech).
/// </summary>
public sealed class MauiSpeechRecognizer : ISpeechRecognizer
{
    private readonly IVfDialogService _dialogService;
    private readonly SoundGate _gate;
    private CancellationTokenSource? _activeCts;

#if ANDROID
    private Android.Speech.SpeechRecognizer? _androidRecognizer;
    private Platforms.Android.AndroidDictation? _dictation;

    public bool HearsVietnamese => true;

    /// <summary>Dừng nghe và giữ lại câu vừa nói. Mặc định của giao diện này là hủy, nên trước đây bấm dừng là mất câu.</summary>
    public Task StopAsync()
    {
        if (_dictation is { } dictation) dictation.Finish();
        else MainThread.BeginInvokeOnMainThread(() =>
        {
            try { _androidRecognizer?.StopListening(); } catch { }
        });
        return Task.CompletedTask;
    }

    public async Task<SpeechRecognitionResult> DictateAsync(Dictation how, CancellationToken ct = default)
    {
        var permission = await EnsureMicrophonePermissionAsync();
        if (!permission.Granted) return new SpeechRecognitionResult(false, string.Empty, "MICROPHONE_PERMISSION_DENIED", permission.Message, permission.DeniedPermanently);
        if (!IsNativeSpeechSupported) return new SpeechRecognitionResult(false, string.Empty, "SPEECH_SERVICE_UNAVAILABLE", AppStrings.ThietBiChuaBatDichVu);
        await CancelAsync();
        var turn = _activeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        // Thu nhỏ app là micro đóng ngay
        void Leave() => turn.Cancel();
        _gate.WentToBackground += Leave;
        using var dictation = _dictation = new Platforms.Android.AndroidDictation(how);
        try
        {
            await Task.Delay(_gate.MillisecondsUntilQuiet(Environment.TickCount64), turn.Token);
            using var quiet = _gate.Listen();
            return await dictation.RunAsync(turn.Token);
        }
        catch (OperationCanceledException)
        {
            return new SpeechRecognitionResult(false, string.Empty, "CANCELLED", AppStrings.DaDungNghe);
        }
        finally
        {
            _gate.WentToBackground -= Leave;
            if (_dictation == dictation) _dictation = null;
        }
    }

    public Task<SpeechRecognitionResult> ReadAloudAsync(string sentence, int timeoutSeconds, Action<double>? onLevel = null, CancellationToken ct = default) =>
        DictateAsync(new Dictation("en-US", TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 3, 60)), UntilPause: true, OnOpen: () => onLevel?.Invoke(0.05), OnLevel: onLevel,
            ExpectedWords: sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length), ct);
#elif WINDOWS
    private Platforms.Windows.Speech.WindowsListener? _listener;

    public void Prepare()
    {
        if (IsNativeSpeechSupported) _ = Platforms.Windows.Speech.VoskEars.WarmAsync();
    }

    public Task StopAsync()
    {
        _listener?.Finish();
        return Task.CompletedTask;
    }

    public async Task<SpeechRecognitionResult> DictateAsync(Dictation how, CancellationToken ct = default)
    {
        if (!IsNativeSpeechSupported) return new SpeechRecognitionResult(false, string.Empty, "FALLBACK_MANUAL_INPUT", AppStrings.NhanDangGiongNoiTrucTiep);
        await CancelAsync();
        if (await Platforms.Windows.Speech.MicAccess.AskAsync(_dialogService) is { } refused) return refused;
        var turn = _activeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        void Leave() => turn.Cancel();
        _gate.WentToBackground += Leave;
        try
        {
            var listener = _listener = new Platforms.Windows.Speech.WindowsListener(_gate);
            return await listener.DictateAsync(how, turn.Token);
        }
        finally
        {
            _gate.WentToBackground -= Leave;
        }
    }
#endif

    public MauiSpeechRecognizer(IVfDialogService dialogService, SoundGate gate)
    {
        _gate = gate;
        _dialogService = dialogService;
    }

    public bool IsNativeSpeechSupported
    {
        get
        {
#if ANDROID
            return Android.Speech.SpeechRecognizer.IsRecognitionAvailable(Android.App.Application.Context);
#elif VF_APPLE
            return Platforms.Apple.AppleListener.IsSupported;
#elif WINDOWS
            return Platforms.Windows.Speech.VoskEars.Installed;
#else
            return false;
#endif
        }
    }

    public async Task<SpeechRecognitionResult> RecognizeOnceAsync(
        string locale = "en-US",
        int timeoutSeconds = 12,
        Action<double>? onRmsLevelChanged = null,
        CancellationToken ct = default,
        IReadOnlyList<string>? choices = null)
    {
#if ANDROID
        var permissionResult = await EnsureMicrophonePermissionAsync();
        if (!permissionResult.Granted)
        {
            return new SpeechRecognitionResult(
                IsSuccess: false,
                Transcript: string.Empty,
                ErrorCode: "MICROPHONE_PERMISSION_DENIED",
                ErrorMessage: permissionResult.Message,
                PermissionDeniedPermanently: permissionResult.DeniedPermanently);
        }

        if (!IsNativeSpeechSupported)
        {
            return new SpeechRecognitionResult(
                IsSuccess: false,
                Transcript: string.Empty,
                ErrorCode: "SPEECH_SERVICE_UNAVAILABLE",
                ErrorMessage: AppStrings.ThietBiChuaBatDichVu);
        }

        using var quiet = _gate.Listen();
        await CancelAsync();
        _activeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _activeCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 3, 60)));

        var tcs = new TaskCompletionSource<SpeechRecognitionResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var reg = _activeCts.Token.Register(() =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try { _androidRecognizer?.StopListening(); } catch { }
            });
            tcs.TrySetResult(new SpeechRecognitionResult(
                IsSuccess: false,
                Transcript: string.Empty,
                ErrorCode: "TIMEOUT",
                ErrorMessage: AppStrings.HetThoiGianNgheHayThu));
        });

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            var context = Android.App.Application.Context;
            _androidRecognizer = Android.Speech.SpeechRecognizer.CreateSpeechRecognizer(context);
            var listener = new AndroidRecognitionListener(tcs, onRmsLevelChanged);
            _androidRecognizer.SetRecognitionListener(listener);

            var intent = new Android.Content.Intent(Android.Speech.RecognizerIntent.ActionRecognizeSpeech);
            intent.PutExtra(Android.Speech.RecognizerIntent.ExtraLanguageModel, Android.Speech.RecognizerIntent.LanguageModelFreeForm);
            intent.PutExtra(Android.Speech.RecognizerIntent.ExtraLanguage, locale);
            intent.PutExtra(Android.Speech.RecognizerIntent.ExtraLanguagePreference, locale);
            intent.PutExtra(Android.Speech.RecognizerIntent.ExtraPartialResults, true);
            intent.PutExtra(Android.Speech.RecognizerIntent.ExtraMaxResults, 5);

            _androidRecognizer.StartListening(intent);
        });

        try
        {
            return await tcs.Task;
        }
        finally
        {
            await CleanupAndroidRecognizerAsync();
        }
#elif VF_APPLE
        // Hệ thống tự hiện lời giải thích (Info.plist) và chỉ hỏi một lần; đã từ chối thì phải vào Cài đặt
        if (!await AllowedAsync<Permissions.Microphone>() || !await AllowedAsync<Permissions.Speech>())
        {
            return new SpeechRecognitionResult(false, string.Empty, "MICROPHONE_PERMISSION_DENIED", AppStrings.QuyenMicroDaBiTatVinh, PermissionDeniedPermanently: true);
        }

        if (!IsNativeSpeechSupported) return new SpeechRecognitionResult(false, string.Empty, "SPEECH_SERVICE_UNAVAILABLE", AppStrings.ThietBiChuaBatDichVu);

        using var quiet = _gate.Hold();
        await CancelAsync();
        var limit = _activeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 3, 60)));
        using var listener = new Platforms.Apple.AppleListener(locale);
        string? heard = await listener.ListenAsync(onRmsLevelChanged, limit.Token);
        onRmsLevelChanged?.Invoke(0.05);
        return heard switch
        {
            null => new SpeechRecognitionResult(false, string.Empty, "NOT_RECOGNIZED", AppStrings.KhongTheNhanDangGiongNoi),
            "" => new SpeechRecognitionResult(false, string.Empty, "NO_MATCH", AppStrings.KhongNgheThayGiongNoiHay),
            _ => new SpeechRecognitionResult(true, heard)
        };
#elif WINDOWS
        if (!IsNativeSpeechSupported) return new SpeechRecognitionResult(false, string.Empty, "FALLBACK_MANUAL_INPUT", AppStrings.NhanDangGiongNoiTrucTiep);
        await CancelAsync();
        if (await Platforms.Windows.Speech.MicAccess.AskAsync(_dialogService) is { } refused) return refused;
        var turn = _activeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var listener = _listener = new Platforms.Windows.Speech.WindowsListener(_gate);
        return await listener.ListenAsync(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 3, 60)), choices, onRmsLevelChanged, turn.Token);
#else
        await Task.CompletedTask;
        return new SpeechRecognitionResult(
            IsSuccess: false,
            Transcript: string.Empty,
            ErrorCode: "FALLBACK_MANUAL_INPUT",
            ErrorMessage: AppStrings.NhanDangGiongNoiTrucTiep);
#endif
    }

    public async Task CancelAsync()
    {
        try
        {
            _activeCts?.Cancel();
            _activeCts?.Dispose();
            _activeCts = null;
        }
        catch
        {
        }

#if ANDROID
        await CleanupAndroidRecognizerAsync();
#else
        await Task.CompletedTask;
#endif
    }

#if VF_APPLE
    private static async Task<bool> AllowedAsync<TPermission>() where TPermission : Permissions.BasePermission, new() =>
        await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<TPermission>) == PermissionStatus.Granted;
#endif

#if ANDROID
    private async Task<(bool Granted, bool DeniedPermanently, string Message)> EnsureMicrophonePermissionAsync()
    {
        var status = await MainThread.InvokeOnMainThreadAsync(Permissions.CheckStatusAsync<Permissions.Microphone>);
        if (status == PermissionStatus.Granted)
        {
            return (true, false, string.Empty);
        }

        // Giải thích rõ mục đích sử dụng micro trước khi hiện hộp thoại quyền hệ thống (chuẩn Android UX)
        bool agreed = await _dialogService.ConfirmAsync(
            title: AppStrings.CapQuyenMicroDeLuyenNoi,
            message: AppStrings.VinaflashCanQuyenMicroDeNghe,
            confirmText: AppStrings.Continue,
            cancelText: AppStrings.Later);

        if (!agreed)
        {
            return (false, false, AppStrings.BanDaHuyCapQuyenMicro);
        }

        var requested = await _gate.AskingAsync(() => MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<Permissions.Microphone>));
        if (requested == PermissionStatus.Granted)
        {
            return (true, false, string.Empty);
        }

        bool shouldShowRationale = await MainThread.InvokeOnMainThreadAsync(Permissions.ShouldShowRationale<Permissions.Microphone>);
        bool deniedPermanently = !shouldShowRationale;
        string msg = deniedPermanently
            ? AppStrings.QuyenMicroDaBiTatVinh
            : AppStrings.ChuaCoQuyenMicroBanCo;

        return (false, deniedPermanently, msg);
    }

    private async Task CleanupAndroidRecognizerAsync()
    {
        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            try
            {
                _androidRecognizer?.Cancel();
                _androidRecognizer?.Destroy();
                _androidRecognizer?.Dispose();
                _androidRecognizer = null;
            }
            catch
            {
            }
        });
    }

    private sealed class AndroidRecognitionListener : Java.Lang.Object, Android.Speech.IRecognitionListener
    {
        private readonly TaskCompletionSource<SpeechRecognitionResult> _tcs;
        private readonly Action<double>? _onRms;
        private string _latestPartial = string.Empty;

        public AndroidRecognitionListener(TaskCompletionSource<SpeechRecognitionResult> tcs, Action<double>? onRms)
        {
            _tcs = tcs;
            _onRms = onRms;
        }

        public void OnReadyForSpeech(Android.OS.Bundle? @params)
        {
            // Nơi gọi chờ tín hiệu đầu tiên này mới mời nói
            BongTimes.Ears("ready");
            _onRms?.Invoke(0.05);
        }

        public void OnBeginningOfSpeech() => BongTimes.Ears("begin");
        public void OnBufferReceived(byte[]? buffer) { }
        public void OnEndOfSpeech() => _onRms?.Invoke(0.05);
        public void OnEvent(int eventType, Android.OS.Bundle? @params) { }

        public void OnRmsChanged(float rmsdB)
        {
            // Android rmsdB thường dao động -2..10 dB -> chuẩn hóa về 0..1 cho sóng âm
            double normalized = Math.Clamp((rmsdB + 2.0) / 12.0, 0.05, 1.0);
            _onRms?.Invoke(normalized);
        }

        public void OnPartialResults(Android.OS.Bundle? partialResults)
        {
            var matches = partialResults?.GetStringArrayList(Android.Speech.SpeechRecognizer.ResultsRecognition);
            if (matches is { Count: > 0 } && !string.IsNullOrWhiteSpace(matches[0]))
            {
                _latestPartial = matches[0];
            }
        }

        public void OnResults(Android.OS.Bundle? results)
        {
            var matches = results?.GetStringArrayList(Android.Speech.SpeechRecognizer.ResultsRecognition);
            BongTimes.Ears($"results {matches?.FirstOrDefault()}");
            string transcript = (matches is { Count: > 0 } && !string.IsNullOrWhiteSpace(matches[0]))
                ? matches[0]
                : _latestPartial;

            _tcs.TrySetResult(new SpeechRecognitionResult(
                IsSuccess: !string.IsNullOrWhiteSpace(transcript),
                Transcript: transcript ?? string.Empty,
                ErrorCode: string.IsNullOrWhiteSpace(transcript) ? "NO_MATCH" : null,
                ErrorMessage: string.IsNullOrWhiteSpace(transcript) ? AppStrings.ChuaNgheRoCauCuaBan : null,
                Alternatives: matches?.ToList()));
        }

        public void OnError(Android.Speech.SpeechRecognizerError error)
        {
            BongTimes.Ears($"error {error}");
            if (!string.IsNullOrWhiteSpace(_latestPartial))
            {
                _tcs.TrySetResult(new SpeechRecognitionResult(true, _latestPartial));
                return;
            }

            string message = error switch
            {
                Android.Speech.SpeechRecognizerError.NoMatch => AppStrings.ChuaNhanDienDuocLoiNoi,
                Android.Speech.SpeechRecognizerError.SpeechTimeout => AppStrings.KhongNgheThayGiongNoiHay,
                Android.Speech.SpeechRecognizerError.InsufficientPermissions => AppStrings.UngDungChuaDuocCapQuyen,
                Android.Speech.SpeechRecognizerError.Network or Android.Speech.SpeechRecognizerError.NetworkTimeout
                    => AppStrings.NhanDangGiongNoiTrenMay,
                _ => AppStrings.KhongTheNhanDangGiongNoi
            };

            _tcs.TrySetResult(new SpeechRecognitionResult(false, string.Empty, error.ToString(), message));
        }
    }
#endif
}
