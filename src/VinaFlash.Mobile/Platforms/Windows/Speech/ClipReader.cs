using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Streams;

namespace VinaFlash.Mobile.Platforms.Windows.Speech;

/// <summary>Giải nén một tệp giọng đọc thành sóng âm thô bằng bộ giải mã có sẵn của Windows, để phát chung đường với giọng của máy.</summary>
internal static class ClipReader
{
    public const uint Rate = 24000;

    public static async Task<(short[] Samples, int Rate)> ReadAsync(string path, CancellationToken ct)
    {
        MissingParts.Check("aac");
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

/// <summary>Bản thử giả làm máy thiếu bộ phận của Windows: VF_THIEU=aac,giong,media. Bản thật không làm gì.</summary>
internal static class MissingParts
{
    [System.Diagnostics.Conditional("VF_DEV"), System.Diagnostics.Conditional("VF_LAB")]
    public static void Check(string part)
    {
#if VF_DEV || VF_LAB
        if (Environment.GetEnvironmentVariable("VF_THIEU")?.Split(',').Contains(part) == true) throw new System.Runtime.InteropServices.COMException(part, unchecked((int)0x80040154));
#endif
    }
}
