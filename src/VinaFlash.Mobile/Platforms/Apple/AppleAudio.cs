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
    // Chỉ đụng tới trên luồng giao diện
    private readonly Dictionary<int, (AVAudioPlayer Player, Ending Ending)> _players = [];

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
        OnMain(() =>
        {
            AppleAudio.Quiet();
            if (AVAudioPlayer.FromData(data, out _) is not { } player) return;
            player.Volume = (float)volume;
            var ending = new Ending(() => Stop(voice));
            player.Delegate = ending;
            _players[voice] = (player, ending);
            player.Play();
        });
    }

    public void SetVolume(int voice, double volume) => OnMain(() =>
    {
        if (_players.TryGetValue(voice, out var sound)) sound.Player.Volume = (float)volume;
    });

    public void Stop(int voice) => OnMain(() => Release(voice));

    public void StopAll() => OnMain(() =>
    {
        foreach (int voice in _players.Keys.ToArray()) Release(voice);
    });

    private void Release(int voice)
    {
        if (!_players.Remove(voice, out var sound)) return;
        // Gỡ người nghe trước: hệ thống không giữ nó lại, lời báo tới sau khi đã hủy sẽ làm sập app
        sound.Player.Delegate = null;
        sound.Player.Stop();
        sound.Player.Dispose();
        sound.Ending.Dispose();
    }

    /// <summary>Tiếng được gọi từ nhiều luồng, còn trình phát báo xong trên luồng giao diện: dồn về một luồng để không hủy lúc đang báo.</summary>
    private static void OnMain(Action action) => MainThread.BeginInvokeOnMainThread(() =>
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            // Lỗi âm thanh không bao giờ được làm gián đoạn việc học
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    });

    /// <summary>Đợi trình phát báo xong hẳn rồi mới hủy nó. Hủy ngay trong lời báo là hủy thứ hệ thống còn đang dùng.</summary>
    private sealed class Ending(Action ended) : AVAudioPlayerDelegate
    {
        public override void FinishedPlaying(AVAudioPlayer player, bool flag) => CoreFoundation.DispatchQueue.MainQueue.DispatchAsync(ended);

        public override void DecoderError(AVAudioPlayer player, NSError? error) => CoreFoundation.DispatchQueue.MainQueue.DispatchAsync(ended);
    }
}
