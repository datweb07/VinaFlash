using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Streams;

namespace VinaFlash.Mobile.Platforms.Windows.Speech;

/// <summary>Giải nén một tệp giọng đọc thành sóng âm thô bằng bộ giải mã có sẵn của Windows, để phát chung đường với giọng của máy.</summary>
internal static class ClipReader
{
    private const uint Rate = 24000;

    public static async Task<(short[] Samples, int Rate)> ReadAsync(string path, CancellationToken ct)
    {
        var file = await StorageFile.GetFileFromPathAsync(path).AsTask(ct).ConfigureAwait(false);
        using var source = await file.OpenReadAsync().AsTask(ct).ConfigureAwait(false);
        using var wave = new InMemoryRandomAccessStream();
        var format = MediaEncodingProfile.CreateWav(AudioEncodingQuality.Low);
        format.Audio = AudioEncodingProperties.CreatePcm(Rate, 1, 16);
        var ready = await new MediaTranscoder().PrepareStreamTranscodeAsync(source, wave, format).AsTask(ct).ConfigureAwait(false);
        if (!ready.CanTranscode) return ([], 0);
        await ready.TranscodeAsync().AsTask(ct).ConfigureAwait(false);
        wave.Seek(0);
        using var copy = new MemoryStream();
        await wave.AsStreamForRead().CopyToAsync(copy, ct).ConfigureAwait(false);
        return WindowsVoice.Read(copy.ToArray());
    }
}
