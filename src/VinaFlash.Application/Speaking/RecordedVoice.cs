using System.Diagnostics;
using VinaFlash.Application.Characters;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;

namespace VinaFlash.Application.Speaking;

/// <summary>Phần phát tệp riêng của từng nền tảng.</summary>
public interface IClipPlayer
{
    /// <summary>
    /// Phát trọn một tệp rồi mới trả về. <paramref name="started"/> được gọi lúc loa bắt đầu kêu.
    /// Trả false nếu không phát được chút nào, để nơi gọi dùng giọng của máy.
    /// </summary>
    Task<bool> PlayAsync(string file, Action started, CancellationToken ct);

    /// <summary>Sắp cần phát: mở loa sẵn nếu nền tảng này cần.</summary>
    void Prepare() { }
}

/// <summary>
/// Bọc quanh giọng đọc của máy: câu nào có sẵn tệp thì phát tệp, còn lại đọc như cũ. Màn hình không cần biết.
/// Mỗi lúc chỉ có một giọng: bắt đầu câu mới là dừng cả tệp đang phát lẫn bộ đọc của máy.
/// </summary>
public sealed class RecordedVoice : ITextToSpeechService
{
    private readonly ITextToSpeechService _device;
    private readonly IClipPlayer _player;
    private readonly SoundGate _gate;
    private readonly Func<bool> _wanted;
    private readonly Lazy<Task<VoiceBook>> _book;
    private readonly object _sync = new();
    private readonly TimeSpan _patience;
    private Task _leaving = Task.CompletedTask;
    private CancellationTokenSource? _turn;
    private bool _fromFile;
    private bool _marking;

    /// <param name="wanted">Người học đang chọn giọng tự nhiên.</param>
    /// <param name="patience">Chờ câu trước rời loa tối đa bao lâu, mặc định 300 ms.</param>
    public RecordedVoice(ITextToSpeechService device, IClipPlayer player, SoundGate gate, Func<bool> wanted, Func<Task<VoiceBook>> open, TimeSpan? patience = null)
    {
        (_device, _player, _gate, _wanted, _patience) = (device, player, gate, wanted, patience ?? TimeSpan.FromMilliseconds(300));
        _book = new(() => Task.Run(async () =>
        {
            try
            {
                return await open().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex); // thiếu hay hỏng danh sách thì mọi câu dùng giọng của máy
                return VoiceBook.Empty;
            }
        }));
        gate.ListeningStarted += EndTurn;
        device.Speaking += part =>
        {
            // Bộ đọc của máy báo im muộn: đừng xóa phần tô chữ của tệp vừa phát sau nó
            lock (_sync) if (_fromFile) return;
            Speaking?.Invoke(part);
        };
    }

    public event Action<SpokenPart?>? Speaking;

    public double? MouthNow => _device.MouthNow;

    public Task SpeakAsync(string text, string languageCode = "en-US", CancellationToken ct = default) =>
        SayAsync(text, languageCode, 1, mine => _device.SpeakAsync(text, languageCode, mine), ct);

    public Task SpeakSlowlyAsync(string text, CancellationToken ct = default) =>
        SayAsync(text, "en-US", 0.55, mine => _device.SpeakSlowlyAsync(text, mine), ct);

    // Tốc độ riêng của nhân vật là tính cách, không phải người học xin đọc chậm
    public Task SpeakAsAsync(string text, CastMember who, CancellationToken ct = default) =>
        SayAsync(text, "en-US", Cast.Find(who.Code) is { } usual ? who.Rate / usual.Rate : who.Rate, mine => _device.SpeakAsAsync(text, who, mine), ct);

    public Task SpeakAtAsync(string text, string languageCode, double rate, CancellationToken ct = default) =>
        SayAsync(text, languageCode, rate, mine => _device.SpeakAtAsync(text, languageCode, rate, mine), ct);

    public async Task<IReadOnlyList<string>> EnglishVoicesAsync()
    {
        var voices = await _device.EnglishVoicesAsync().ConfigureAwait(false);
        return _wanted() && (await _book.Value.ConfigureAwait(false)).Count > 0 ? [.. voices.Union(["en-US", "en-GB"], StringComparer.OrdinalIgnoreCase)] : voices;
    }

    public ISpeechTurn BeginTurn(SpeechTurnOptions options, CancellationToken ct = default)
    {
        EndTurn();
        return _device.BeginTurn(options, ct);
    }

    public void Prepare(SpeechTurnOptions? voice = null)
    {
        _device.Prepare(voice); // câu không có tệp vẫn cần bộ đọc của máy
        if (voice is not null || !_wanted()) return;
        _ = _book.Value;
        _player.Prepare();
    }

    public void Stop()
    {
        EndTurn();
        _device.Stop();
    }

    private void EndTurn()
    {
        lock (_sync)
        {
            _turn?.Cancel();
            _turn = null;
            _fromFile = false;
        }
    }

    private async Task SayAsync(string text, string language, double rate, Func<CancellationToken, Task> device, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text) || _gate.IsListening) return;
        // Giành lượt trước khi tra danh sách, để câu bấm sau luôn thắng câu bấm trước
        using var mine = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var left = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task before;
        lock (_sync)
        {
            _turn?.Cancel();
            _turn = mine;
            before = _leaving;
            // Câu sau chờ câu này lẫn những câu trước nó còn chưa rời loa
            _leaving = before.IsCompleted ? left.Task : Task.WhenAll(before, left.Task);
        }

        try
        {
            // Lần đầu mở danh sách có thể lâu, đừng tính vào thời gian chờ loa
            var take = _wanted() ? (await _book.Value.WaitAsync(mine.Token).ConfigureAwait(false)).Find(text, language, rate) : null;
            try
            {
                // Câu trước vừa bị dừng còn cần một chút để rời loa
                await before.WaitAsync(_patience, mine.Token).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // Bộ đọc kẹt thì cũng không bắt người học chờ
            }

            if (take is not null && await PlayAsync(text.Trim(), rate < VoiceBook.SlowBelow, take, mine).ConfigureAwait(false)) return;
            lock (_sync)
            {
                if (_turn != mine) return;
                _fromFile = false;
            }

            await device(mine.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Câu khác chen vào khi câu này còn đang đợi
        }
        finally
        {
            left.SetResult();
            bool unfinished;
            lock (_sync)
            {
                bool last = _turn is null || _turn == mine;
                if (_turn == mine) (_turn, _fromFile) = (null, false);
                // Câu trước nhường lượt cho câu này nên chưa báo xong; câu này lại bị hủy giữa chừng thì phải báo hộ
                unfinished = last && _marking;
                if (last) _marking = false;
            }

            if (unfinished) Speaking?.Invoke(null);
        }
    }

    /// <summary>Trả false khi chưa ai nghe được gì, để nơi gọi đọc bằng giọng của máy.</summary>
    private async Task<bool> PlayAsync(string text, bool slow, VoiceTake take, CancellationTokenSource mine)
    {
        lock (_sync)
        {
            if (_turn != mine) return true;
            _fromFile = true;
        }

        _device.Stop();
        if (_gate.IsListening) return true;
        using var quiet = _gate.Hold();
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(mine.Token);
        var follow = Task.CompletedTask;
        bool heard = false;
        try
        {
            lock (_sync) _marking = true;
            Speaking?.Invoke(new SpokenPart(text, slow));
            return await _player.PlayAsync(take.File, () =>
            {
                heard = true;
                follow = FollowAsync(text, slow, take.Words, ended.Token);
            }, mine.Token).ConfigureAwait(false) || heard;
        }
        catch (OperationCanceledException)
        {
            return true; // câu khác chen vào, hoặc người học rời trang
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            return heard; // đã nghe một phần thì không đọc lại bằng giọng khác
        }
        finally
        {
            ended.Cancel();
            await follow.ConfigureAwait(false); // từ cuối báo xong rồi mới được báo hết câu, nếu không chữ kẹt sáng
            // Câu khác đã chen vào thì câu đó mới là câu đang đọc
            bool last;
            lock (_sync)
            {
                last = _turn is null || _turn == mine;
                if (last) _marking = false;
            }

            if (last) Speaking?.Invoke(null);
        }
    }

    /// <summary>Báo từng từ theo mốc đã đo sẵn trong tệp.</summary>
    private async Task FollowAsync(string text, bool slow, IReadOnlyList<VoiceWord> words, CancellationToken ct)
    {
        try
        {
            long from = Stopwatch.GetTimestamp();
            foreach (var word in words)
            {
                var wait = TimeSpan.FromMilliseconds(word.Milliseconds) - Stopwatch.GetElapsedTime(from);
                if (wait > TimeSpan.Zero) await Task.Delay(wait, ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested) return;
                Speaking?.Invoke(new SpokenPart(text, slow, word.Start, word.Length));
            }
        }
        catch (OperationCanceledException)
        {
            // Tệp đã hết hoặc bị dừng
        }
    }
}
