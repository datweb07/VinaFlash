using System.Collections.Concurrent;
using System.Text;
using FluentAssertions;
using VinaFlash.Application.Characters;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Speaking;
using Xunit;

namespace VinaFlash.Tests;

/// <summary>Giọng dựng sẵn bọc quanh giọng của máy: đúng tệp, mỗi lúc một giọng, micro mở thì im.</summary>
public sealed class RecordedVoiceTests
{
    private const string Index = """{"good morning":{"n":["gm-n",0,4,0,5,7,30],"s":["gm-s",0,4,0,5,7,60]},"is he at home?":{"n":["he-n",0,14,0],"g":["he-g",0,14,0]}}""";

    private readonly SoundGate _gate = new();
    private readonly FakeDevice _device = new();
    private readonly FakePlayer _player = new();
    private readonly ConcurrentQueue<SpokenPart?> _parts = new();
    private bool _natural = true;

    private RecordedVoice Voice(string index = Index, TimeSpan? patience = null)
    {
        var voice = new RecordedVoice(_device, _player, _gate, () => _natural, () => VoiceBook.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(index))), patience);
        voice.Speaking += _parts.Enqueue;
        return voice;
    }

    [Fact]
    public async Task ALineWithAFile_PlaysIt_AndLightsEachWord()
    {
        // Tệp giả hết sau khi từ cuối đã sáng. Hẹn giờ cho cả hai thì máy bận có khi báo hết tệp trước
        var lastWord = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var voice = Voice();
        voice.Speaking += part =>
        {
            if (part is { Start: 5 }) lastWord.TrySetResult();
        };
        _player.Until = lastWord.Task;
        await voice.SpeakAsync(" Good Morning ").WaitAsync(TimeSpan.FromSeconds(20));
        _player.Played.Should().Equal("gm-n");
        _device.Said.Should().BeEmpty();
        _parts.Should().Equal(new SpokenPart("Good Morning", false), new SpokenPart("Good Morning", false, 0, 4), new SpokenPart("Good Morning", false, 5, 7), null);
        _gate.IsMuted.Should().BeFalse("đọc xong thì trả loa cho hiệu ứng");
    }

    [Fact]
    public async Task EachWayOfSpeaking_FindsItsOwnFile_OrFallsBackToTheDevice()
    {
        var voice = Voice();
        await voice.SpeakSlowlyAsync("good morning");
        await voice.SpeakAsAsync("good morning", Cast.Com);
        await voice.SpeakAsAsync("good morning", Cast.Co with { Rate = Cast.Co.Rate * 0.65 });
        await voice.SpeakAtAsync("Is he at home?", "en-GB", 1);
        _player.Played.Should().Equal("gm-s", "gm-n", "gm-s", "he-g");
        _device.Said.Should().BeEmpty();

        await voice.SpeakAsync("The admin changed this line.");
        await voice.SpeakAtAsync("Is he at home?", "en-IN", 1);
        await voice.SpeakSlowlyAsync("Is he at home?");
        _device.Said.Should().Equal("The admin changed this line.", "Is he at home?", "Is he at home?");
        _player.Played.Should().HaveCount(4);
    }

    [Fact]
    public async Task ChoosingTheDeviceVoice_NeverTouchesTheFiles()
    {
        _natural = false;
        var voice = Voice();
        await voice.SpeakAsync("good morning");
        _device.Said.Should().Equal("good morning");
        _player.Played.Should().BeEmpty();
        (await voice.EnglishVoicesAsync()).Should().Equal("en-IN");
        _natural = true;
        (await voice.EnglishVoicesAsync()).Should().Equal("en-IN", "en-US", "en-GB");
    }

    [Theory]
    [InlineData("không phải json")]
    [InlineData("{}")]
    public async Task ABrokenOrEmptyList_IsJustTheDeviceVoice(string index)
    {
        await Voice(index).SpeakAsync("good morning");
        _device.Said.Should().Equal("good morning");
    }

    [Theory]
    [InlineData(false, 1)] // tệp không mở được: đọc bằng giọng máy
    [InlineData(true, 0)] // hỏng giữa chừng: không đọc lại câu đó bằng giọng khác
    public async Task AFailingFile_NeverGivesTwoVoicesInOneLine(bool afterStart, int deviceLines)
    {
        _player.Fail = true;
        _player.FailAfterStart = afterStart;
        await Voice().SpeakAsync("good morning");
        _device.Said.Should().HaveCount(deviceLines);
        _parts.Last().Should().BeNull();
        _gate.IsMuted.Should().BeFalse();
    }

    [Fact]
    public async Task ANewLine_CutsTheOldOne_WhicheverVoiceItUsed()
    {
        _player.Length = _device.Length = 5000;
        var voice = Voice();
        var file = voice.SpeakAsync("good morning");
        await _player.Started.WaitAsync(TimeSpan.FromSeconds(5));
        var device = voice.SpeakAsync("Something new");
        await file.WaitAsync(TimeSpan.FromSeconds(2));
        await _device.Started.WaitAsync(TimeSpan.FromSeconds(5));
        _parts.Last().Should().Be(new SpokenPart("Something new", false), "câu cũ kết thúc muộn không được xóa phần tô chữ của câu mới");

        var again = voice.SpeakAsync("good morning");
        await device.WaitAsync(TimeSpan.FromSeconds(2));
        await _player.Started.WaitAsync(TimeSpan.FromSeconds(5));
        _device.Now.Should().Be(0);
        voice.Stop();
        await again.WaitAsync(TimeSpan.FromSeconds(2));
        _player.Now.Should().Be(0);
        _parts.Last().Should().BeNull();
    }

    [Fact]
    public async Task HammeringTheButton_NeverPlaysTwoAtOnce()
    {
        _player.Length = _device.Length = 15;
        // Máy CI nghẽn có khi mất hơn 300 ms mới dừng xong câu cũ; ca kẹt loa có test riêng ở dưới
        var voice = Voice(patience: TimeSpan.FromSeconds(20));
        var all = Enumerable.Range(0, 60).Select(async i =>
        {
            await Task.Delay(i * 3);
            await voice.SpeakAsync(i % 2 == 0 ? "good morning" : "Something new");
        });
        await Task.WhenAll(all).WaitAsync(TimeSpan.FromSeconds(20));
        // Máy bận thì các lần bấm dồn lại, có khi chỉ một trong hai bên kịp đọc; điều phải giữ là không bao giờ hai tiếng một lúc
        _player.Most.Should().BeLessThanOrEqualTo(1);
        _device.Most.Should().BeLessThanOrEqualTo(1);
        (_player.Most + _device.Most).Should().BeGreaterThan(0);
        _gate.IsMuted.Should().BeFalse();
        _parts.Last().Should().BeNull();
    }

    [Fact]
    public async Task AStuckSpeaker_DoesNotKeepTheLearnerWaiting()
    {
        _player.Length = _player.Leaving = 5000;
        var voice = Voice();
        var stuck = voice.SpeakAsync("good morning");
        await _player.Started.WaitAsync(TimeSpan.FromSeconds(10));
        var next = voice.SpeakAsync("Something new");
        await _device.Started.WaitAsync(TimeSpan.FromSeconds(4));
        stuck.IsCompleted.Should().BeFalse("câu cũ vẫn chưa rời loa");
        await next.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task AFirstPressWhileTheListIsStillLoading_NeverLeadsToTwoVoices()
    {
        // Danh sách giọng mở lâu hơn thời gian một câu chịu chờ câu trước.
        // Cho chờ hẳn 5 giây: để 300 ms như app thì máy CI nghẽn hết giờ thật, và phát luôn lúc đó là đúng ý (xem AStuckSpeaker)
        var patience = TimeSpan.FromSeconds(5);
        var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var voice = new RecordedVoice(_device, _player, _gate, () => true, async () =>
        {
            await opened.Task;
            return await VoiceBook.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(Index)));
        }, patience);
        _player.Length = 60_000;
        var first = voice.SpeakAsync("good morning");
        var second = voice.SpeakAsync("good morning");
        await Task.Delay(patience + TimeSpan.FromMilliseconds(500));
        opened.SetResult();
        await _player.Started.WaitAsync(TimeSpan.FromSeconds(10));

        // Câu đang phát cần một chút mới rời loa; câu mới phải đợi nó
        _player.Leaving = 150;
        var third = voice.SpeakAsync("good morning");
        await _player.Started.WaitAsync(TimeSpan.FromSeconds(10));
        voice.Stop();
        await Task.WhenAll(first, second, third).WaitAsync(TimeSpan.FromSeconds(10));
        _player.Most.Should().Be(1);
    }

    [Fact]
    public async Task AnOpenMicrophone_SilencesTheFile_AndNothingStartsUntilItCloses()
    {
        _player.Length = 5000;
        var voice = Voice();
        var line = voice.SpeakAsync("good morning");
        await _player.Started.WaitAsync(TimeSpan.FromSeconds(5));
        using (_gate.Listen())
        {
            await line.WaitAsync(TimeSpan.FromSeconds(2));
            _player.Now.Should().Be(0);
            await voice.SpeakAsync("good morning");
            _player.Played.Should().HaveCount(1);
        }
    }

    [Fact]
    public async Task ATurnWithBong_StopsTheFile_AndStaysWithTheDeviceVoice()
    {
        _player.Length = 5000;
        var voice = Voice();
        var line = voice.SpeakAsync("good morning");
        await _player.Started.WaitAsync(TimeSpan.FromSeconds(5));
        var turn = voice.BeginTurn(new SpeechTurnOptions());
        turn.Say("good morning");
        turn.End();
        await line.WaitAsync(TimeSpan.FromSeconds(2));
        (await turn.Finished).Should().BeTrue();
        _device.Said.Should().Equal("good morning");
    }

    private sealed class FakePlayer : IClipPlayer
    {
        public ConcurrentQueue<string> Played { get; } = new();
        public SemaphoreSlim Started { get; } = new(0);
        public int Length, Now, Most, Leaving;
        public bool Fail, FailAfterStart;
        public Task Until = Task.CompletedTask;

        public async Task<bool> PlayAsync(string file, Action started, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (Fail && !FailAfterStart) return false;
            Most = Math.Max(Most, Interlocked.Increment(ref Now));
            try
            {
                Played.Enqueue(file);
                started();
                Started.Release();
                if (Fail) throw new InvalidOperationException("hỏng");
                await Task.Delay(Length, ct);
                await Until.WaitAsync(ct);
                return true;
            }
            finally
            {
                if (Leaving > 0) await Task.Delay(Leaving, CancellationToken.None);
                Interlocked.Decrement(ref Now);
            }
        }
    }

    private sealed class FakeDevice : ITextToSpeechService
    {
        private CancellationTokenSource _cts = new();
        private readonly object _sync = new();
        public ConcurrentQueue<string> Said { get; } = new();
        public SemaphoreSlim Started { get; } = new(0);
        public int Length, Now, Most;
        public event Action<SpokenPart?>? Speaking;

        public async Task SpeakAsync(string text, string languageCode = "en-US", CancellationToken ct = default)
        {
            CancellationTokenSource mine;
            lock (_sync)
            {
                _cts.Cancel();
                mine = _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            }

            Most = Math.Max(Most, Interlocked.Increment(ref Now));
            Said.Enqueue(text);
            Speaking?.Invoke(new SpokenPart(text, false));
            Started.Release();
            try
            {
                await Task.Delay(Length, mine.Token);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                Interlocked.Decrement(ref Now);
                bool last;
                lock (_sync) last = _cts == mine;
                if (last) Speaking?.Invoke(null);
            }
        }

        public Task<IReadOnlyList<string>> EnglishVoicesAsync() => Task.FromResult<IReadOnlyList<string>>(["en-IN"]);

        public void Stop()
        {
            lock (_sync) _cts.Cancel();
        }
    }
}
