using AVFoundation;
using Foundation;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>
/// Cách app chiếm loa của máy. Bình thường là "góp tiếng": nhạc của người dùng vẫn chạy và công tắc im lặng tắt được hiệu ứng.
/// Chỉ khi đọc mẫu hoặc ghi âm mới xin quyền phát thật, xong thì trả lại ngay.
/// </summary>
internal static class AppleAudio
{
    private static AVAudioSession Session => AVAudioSession.SharedInstance();

    public static void Quiet()
    {
        // Thư viện ghi âm tự đổi kiểu phát rồi để nguyên, nên lần nào cũng nhìn lại trước khi kêu
        if (Session.Category == AVAudioSessionCategory.Ambient.GetConstant()) return;
        Check(Session.SetCategory(AVAudioSessionCategory.Ambient, AVAudioSessionCategoryOptions.MixWithOthers));
    }

    /// <summary>Đọc mẫu: nghe được cả khi máy để im lặng; nhạc đang mở nhỏ lại chứ không dừng.</summary>
    public static void Speak()
    {
        Check(Session.SetCategory(AVAudioSessionCategory.Playback, AVAudioSessionCategoryOptions.DuckOthers));
        Check(Session.SetActive(true));
    }

    public static bool Listen() =>
        Check(Session.SetCategory(AVAudioSessionCategory.PlayAndRecord, AVAudioSessionCategoryOptions.DuckOthers | AVAudioSessionCategoryOptions.DefaultToSpeaker))
        && Check(Session.SetActive(true));

    /// <summary>Trả loa: nhạc của người dùng to lại như cũ.</summary>
    public static void Release()
    {
        Check(Session.SetActive(false, AVAudioSessionSetActiveOptions.NotifyOthersOnDeactivation));
        Quiet();
    }

    private static bool Check(NSError? error)
    {
        if (error is null) return true;
        System.Diagnostics.Debug.WriteLine(error.LocalizedDescription);
        return false;
    }
}

/// <summary>Hiệu ứng âm thanh trên iPhone và Mac. Tệp là bản .caf vì hệ thống không đọc được .ogg.</summary>
internal sealed class SoundPlayer : ISoundPlayer
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, NSData> _sounds = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, AVAudioPlayer> _players = new();

    // Hệ thống không cho app biết công tắc im lặng đang bật; kiểu "góp tiếng" tự im theo công tắc
    public bool IsSilentMode => false;

    public void Load(string file)
    {
        if (_sounds.ContainsKey(file)) return;
        if (NSBundle.MainBundle.GetUrlForResource(file, "caf", "sfx") is { } url && NSData.FromUrl(url) is { } data) _sounds[file] = data;
    }

    public void Play(int voice, string file, double volume)
    {
        if (!_sounds.TryGetValue(file, out var data)) return;
        AppleAudio.Quiet();
        if (AVAudioPlayer.FromData(data, out _) is not { } player) return;
        player.Volume = (float)volume;
        player.FinishedPlaying += (_, _) => Stop(voice);
        _players[voice] = player;
        player.Play();
    }

    public void SetVolume(int voice, double volume)
    {
        if (_players.TryGetValue(voice, out var player)) player.Volume = (float)volume;
    }

    public void Stop(int voice)
    {
        if (!_players.TryRemove(voice, out var player)) return;
        player.Stop();
        player.Dispose();
    }

    public void StopAll()
    {
        foreach (int voice in _players.Keys) Stop(voice);
    }
}
