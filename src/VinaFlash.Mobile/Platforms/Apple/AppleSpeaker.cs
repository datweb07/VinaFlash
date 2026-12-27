using AVFoundation;
using Foundation;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>
/// Gọi thẳng bộ đọc của hệ thống vì bản của MAUI không cho biết đang đọc tới chữ nào và không chọn được giọng tốt đã tải.
/// </summary>
internal sealed class AppleSpeaker : AVSpeechSynthesizerDelegate
{
    // Bộ đọc hỏng giữa chừng có thể không bao giờ báo xong; không để hiệu ứng âm thanh bị giữ im lặng mãi
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(45);

    private readonly AVSpeechSynthesizer _engine = new();
    private readonly object _sync = new();
    private (AVSpeechUtterance Text, TaskCompletionSource Done, Action<int, int> Word)? _current;

    public AppleSpeaker() => _engine.Delegate = this;

    /// <summary>Đọc và báo vị trí từng từ. Trả false nếu máy không có giọng cho ngôn ngữ này.</summary>
    public async Task<bool> SpeakAsync(string text, string languageCode, float rate, float pitch, Action<int, int> word, CancellationToken ct)
    {
        if (VoiceFor(languageCode) is not { } voice) return false;
        // Không tự hủy: bị ngắt thì bộ đọc còn báo về câu này một lúc sau
        var utterance = new AVSpeechUtterance(text)
        {
            Voice = voice,
            Rate = Math.Clamp(AVSpeechUtterance.DefaultSpeechRate * rate, AVSpeechUtterance.MinimumSpeechRate, AVSpeechUtterance.MaximumSpeechRate),
            PitchMultiplier = Math.Clamp(pitch, 0.5f, 2f)
        };
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_sync) _current = (utterance, done, word);
        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            AppleAudio.Speak();
            if (_engine.Speaking) _engine.StopSpeaking(AVSpeechBoundary.Immediate);
            _engine.SpeakUtterance(utterance);
        }).ConfigureAwait(false);
        try
        {
            await done.Task.WaitAsync(Longest, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException)
        {
            // Dừng ở dưới
        }

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            // Câu mới đã chen vào thì để nó đọc, chỉ dừng và trả loa khi câu này còn là câu cuối
            lock (_sync)
            {
                if (_current?.Text != utterance) return;
                _current = null;
            }

            if (_engine.Speaking) _engine.StopSpeaking(AVSpeechBoundary.Immediate);
            AppleAudio.Release();
        }).ConfigureAwait(false);
        return true;
    }

    /// <summary>Ưu tiên giọng nâng cao người dùng đã tải; không thì giọng mặc định của máy.</summary>
    private static AVSpeechSynthesisVoice? VoiceFor(string languageCode) =>
        AVSpeechSynthesisVoice.GetSpeechVoices()
            .Where(v => v.Language == languageCode && v.Quality != AVSpeechSynthesisVoiceQuality.Default)
            .MaxBy(v => (long)v.Quality)
        ?? AVSpeechSynthesisVoice.FromLanguage(languageCode);

    public override void WillSpeakRangeOfSpeechString(AVSpeechSynthesizer synthesizer, NSRange characterRange, AVSpeechUtterance utterance)
    {
        Action<int, int>? word;
        lock (_sync) word = _current is { } now && now.Text == utterance ? now.Word : null;
        word?.Invoke((int)characterRange.Location, (int)characterRange.Length);
    }

    public override void DidFinishSpeechUtterance(AVSpeechSynthesizer synthesizer, AVSpeechUtterance utterance) => Finish(utterance);

    public override void DidCancelSpeechUtterance(AVSpeechSynthesizer synthesizer, AVSpeechUtterance utterance) => Finish(utterance);

    private void Finish(AVSpeechUtterance utterance)
    {
        TaskCompletionSource? done;
        lock (_sync) done = _current is { } now && now.Text == utterance ? now.Done : null;
        done?.TrySetResult();
    }
}
