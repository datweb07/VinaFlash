using VinaFlash.Application.Speaking;

namespace VinaFlash.Mobile.Services.Speaking;

/// <summary>
/// Triển khai <see cref="ISpeechRecognizer"/> theo Phương án (a):
/// - Android: sử dụng Android.Speech.SpeechRecognizer sẵn có (miễn phí, xin quyền micro có giải thích trước).
/// - Windows/Desktop: báo hỗ trợ fallback nhập tay/giả lập để dễ kiểm thử toàn bộ luồng Speaking.
/// </summary>
public sealed class MauiSpeechRecognizer : ISpeechRecognizer
{
    private readonly IVfDialogService _dialogService;
    private CancellationTokenSource? _activeCts;

#if ANDROID
    private Android.Speech.SpeechRecognizer? _androidRecognizer;
#endif

    public MauiSpeechRecognizer(IVfDialogService dialogService)
    {
        _dialogService = dialogService;
    }

    public bool IsNativeSpeechSupported
    {
        get
        {
#if ANDROID
            return Android.Speech.SpeechRecognizer.IsRecognitionAvailable(Android.App.Application.Context);
#else
            return false;
#endif
        }
    }

    public async Task<SpeechRecognitionResult> RecognizeOnceAsync(
        string locale = "en-US",
        int timeoutSeconds = 12,
        Action<double>? onRmsLevelChanged = null,
        CancellationToken ct = default)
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
                ErrorMessage: "Thiết bị chưa bật dịch vụ nhận dạng giọng nói của Android. Bạn có thể nhập câu để tự chấm tạm.");
        }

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
                ErrorMessage: "Hết thời gian nghe. Hãy thử nói lại rõ hơn nhé!"));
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
            intent.PutExtra(Android.Speech.RecognizerIntent.ExtraMaxResults, 1);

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
#else
        await Task.CompletedTask;
        return new SpeechRecognitionResult(
            IsSuccess: false,
            Transcript: string.Empty,
            ErrorCode: "FALLBACK_MANUAL_INPUT",
            ErrorMessage: "Nhận dạng giọng nói trực tiếp dùng Android SpeechRecognizer. Trên Windows, hãy nhập câu nói vào ô bên dưới để chấm phát âm.");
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
            title: "Cấp quyền Micro để luyện nói",
            message: "VinaFlash cần quyền Micro để nghe và chấm phát âm trực tiếp trên thiết bị. Bản ghi âm KHÔNG được lưu trữ hay gửi lên máy chủ mặc định.",
            confirmText: "Tiếp tục",
            cancelText: "Để sau");

        if (!agreed)
        {
            return (false, false, "Bạn đã hủy cấp quyền Micro. Bạn có thể bấm \"Không nói được lúc này\" để tiếp tục bài học.");
        }

        var requested = await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<Permissions.Microphone>);
        if (requested == PermissionStatus.Granted)
        {
            return (true, false, string.Empty);
        }

        bool shouldShowRationale = await MainThread.InvokeOnMainThreadAsync(Permissions.ShouldShowRationale<Permissions.Microphone>);
        bool deniedPermanently = !shouldShowRationale;
        string msg = deniedPermanently
            ? "Quyền Micro đã bị tắt vĩnh viễn. Hãy mở Cài đặt ứng dụng để bật lại quyền Micro."
            : "Chưa có quyền Micro. Bạn có thể thử lại hoặc bấm \"Không nói được lúc này\".";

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

        public void OnReadyForSpeech(Android.OS.Bundle? @params) { }
        public void OnBeginningOfSpeech() { }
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
            string transcript = (matches is { Count: > 0 } && !string.IsNullOrWhiteSpace(matches[0]))
                ? matches[0]
                : _latestPartial;

            _tcs.TrySetResult(new SpeechRecognitionResult(
                IsSuccess: !string.IsNullOrWhiteSpace(transcript),
                Transcript: transcript ?? string.Empty,
                ErrorCode: string.IsNullOrWhiteSpace(transcript) ? "NO_MATCH" : null,
                ErrorMessage: string.IsNullOrWhiteSpace(transcript) ? "Chưa nghe rõ câu của bạn. Hãy thử lại nhé!" : null));
        }

        public void OnError(Android.Speech.SpeechRecognizerError error)
        {
            if (!string.IsNullOrWhiteSpace(_latestPartial))
            {
                _tcs.TrySetResult(new SpeechRecognitionResult(true, _latestPartial));
                return;
            }

            string message = error switch
            {
                Android.Speech.SpeechRecognizerError.NoMatch => "Chưa nhận diện được lời nói. Hãy nói chậm và rõ hơn!",
                Android.Speech.SpeechRecognizerError.SpeechTimeout => "Không nghe thấy giọng nói. Hãy kiểm tra micro và thử lại.",
                Android.Speech.SpeechRecognizerError.InsufficientPermissions => "Ứng dụng chưa được cấp quyền Micro.",
                Android.Speech.SpeechRecognizerError.Network or Android.Speech.SpeechRecognizerError.NetworkTimeout
                    => "Nhận dạng giọng nói trên máy cần kết nối mạng hoặc gói ngôn ngữ offline.",
                _ => "Không thể nhận dạng giọng nói lúc này. Bạn có thể thử lại."
            };

            _tcs.TrySetResult(new SpeechRecognitionResult(false, string.Empty, error.ToString(), message));
        }
    }
#endif
}
