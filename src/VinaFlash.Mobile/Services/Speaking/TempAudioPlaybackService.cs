using VinaFlash.Application.Effects;
#if WINDOWS
// Plugin.Maui.Audio không nạp được trên Windows
using VinaFlash.Mobile.Platforms.Windows.Speech;
using IAudioPlayer = VinaFlash.Mobile.Platforms.Windows.Speech.WindowsClip;
using IAudioRecorder = VinaFlash.Mobile.Platforms.Windows.Speech.WindowsRecorder;
#else
using Plugin.Maui.Audio;
#endif

namespace VinaFlash.Mobile.Services.Speaking;

/// <summary>
/// Ghi âm tạm thời chỉ để người học nghe lại giọng của chính mình và so sánh với TTS.
/// Không lưu trữ lâu dài: file tạm nằm trong CacheDirectory và bị xóa ngay khi gọi ClearTempRecording().
/// </summary>
public interface ITempAudioPlaybackService
{
    bool IsRecording { get; }
    bool HasRecording { get; }

    /// <summary>Vì sao lần thu vừa rồi không bắt đầu được, nếu biết.</summary>
    string? Problem => null;

    Task<bool> StartTempRecordingAsync();
    Task<bool> StopTempRecordingAsync();
    Task PlayTempRecordingAsync();
    void ClearTempRecording();
}

public sealed class MauiTempAudioPlaybackService(SoundGate gate) : ITempAudioPlaybackService
{
    private IDisposable? _quiet;
    private IAudioRecorder? _recorder;
    private IAudioPlayer? _player;
    private string? _tempFilePath;

    public string? Problem { get; private set; }

    public bool IsRecording => _recorder?.IsRecording == true;
    public bool HasRecording => !string.IsNullOrWhiteSpace(_tempFilePath) && File.Exists(_tempFilePath);

    public async Task<bool> StartTempRecordingAsync()
    {
        Problem = null;
        try
        {
#if WINDOWS
            if (await MicAccess.AskAsync() is { } refused)
            {
                Problem = refused.ErrorMessage;
                return false;
            }
#else
            var status = await Permissions.CheckStatusAsync<Permissions.Microphone>();
            if (status != PermissionStatus.Granted)
            {
                status = await Permissions.RequestAsync<Permissions.Microphone>();
                if (status != PermissionStatus.Granted)
                {
                    return false;
                }
            }
#endif

            ClearTempRecording();
            _tempFilePath = Path.Combine(AppFolders.Cache, $"vf_speaking_tmp_{Guid.NewGuid():N}.wav");
            _recorder = AudioManager.Current.CreateRecorder();
#if WINDOWS
            _quiet = gate.Listen();
#else
            _quiet = gate.Hold();
#endif
            await _recorder.StartAsync(_tempFilePath);
            return true;
        }
#if WINDOWS
        catch (MicException ex)
        {
            Problem = MicAccess.Explain(ex.Problem).ErrorMessage;
            ClearTempRecording();
            return false;
        }
#endif
        catch
        {
            ClearTempRecording();
            return false;
        }
    }

    public async Task<bool> StopTempRecordingAsync()
    {
        try
        {
            if (_recorder is not null && _recorder.IsRecording)
            {
                await _recorder.StopAsync();
            }

            return HasRecording;
        }
        catch
        {
            return false;
        }
        finally
        {
            _quiet?.Dispose();
        }
    }

    public async Task PlayTempRecordingAsync()
    {
        if (!HasRecording || string.IsNullOrWhiteSpace(_tempFilePath))
        {
            return;
        }

        try
        {
            StopPlayback();
#if WINDOWS
            if (gate.IsListening) return;
#endif
            var stream = File.OpenRead(_tempFilePath);
            _player = AudioManager.Current.CreatePlayer(stream);
            _player.PlaybackEnded += (_, _) =>
            {
                try
                {
                    _player?.Dispose();
                    _player = null;
                    stream.Dispose();
                }
                catch
                {
                }
            };
            _player.Play();
            await Task.CompletedTask;
        }
        catch
        {
            // Bỏ qua nếu thiết bị không thể phát lại
        }
    }

    public void ClearTempRecording()
    {
        StopPlayback();
        _quiet?.Dispose();
        try
        {
            if (!string.IsNullOrWhiteSpace(_tempFilePath) && File.Exists(_tempFilePath))
            {
                File.Delete(_tempFilePath);
            }
        }
        catch
        {
        }
        finally
        {
            _tempFilePath = null;
        }
    }

    private void StopPlayback()
    {
        // Chưa phát gì thì không đụng tới thư viện ghi âm: trên Windows nó không nạp được và chặn cả bài học
        if (_player is not null) DisposePlayer();
    }

    private void DisposePlayer()
    {
        try
        {
            _player?.Stop();
            _player?.Dispose();
            _player = null;
        }
        catch
        {
        }
    }
}
