using VinaFlash.Application.Effects;
using Plugin.Maui.Audio;

namespace VinaFlash.Mobile.Services.Speaking;

/// <summary>
/// Ghi âm tạm thời chỉ để người học nghe lại giọng của chính mình và so sánh với TTS.
/// Không lưu trữ lâu dài: file tạm nằm trong CacheDirectory và bị xóa ngay khi gọi ClearTempRecording().
/// </summary>
public interface ITempAudioPlaybackService
{
    bool IsRecording { get; }
    bool HasRecording { get; }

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

    public bool IsRecording => _recorder?.IsRecording == true;
    public bool HasRecording => !string.IsNullOrWhiteSpace(_tempFilePath) && File.Exists(_tempFilePath);

    public async Task<bool> StartTempRecordingAsync()
    {
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.Microphone>();
            if (status != PermissionStatus.Granted)
            {
                status = await Permissions.RequestAsync<Permissions.Microphone>();
                if (status != PermissionStatus.Granted)
                {
                    return false;
                }
            }

            ClearTempRecording();
            _tempFilePath = Path.Combine(FileSystem.CacheDirectory, $"vf_speaking_tmp_{Guid.NewGuid():N}.wav");
            _recorder = AudioManager.Current.CreateRecorder();
            _quiet = gate.Hold();
            await _recorder.StartAsync(_tempFilePath);
            return true;
        }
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
