using FluentAssertions;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Learner.Heard;
using VinaFlash.Application.Speaking;

namespace VinaFlash.Tests.Unit;

/// <summary>Phần nghe giọng nói trên Windows không cần micro để thử: tự dừng, giữ im lặng khi nghe, giới hạn từ được chọn.</summary>
public class ListeningTests
{
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(30);

    /// <summary>Đẩy vào một đoạn dài chừng này giây, dừng ngay khi máy bảo xong.</summary>
    private static ListenEnd Play(SpeechEndpointer ends, double seconds, double level, int words)
    {
        for (int i = 0; i < seconds * 1000 / 30; i++)
            if (ends.Push(level, Frame, words) is var end and not ListenEnd.None) return end;
        return ListenEnd.None;
    }

    [Fact]
    public void Stops_ShortlyAfterTheSentence()
    {
        var ends = new SpeechEndpointer(TimeSpan.FromSeconds(12));
        Play(ends, 0.5, -60, 0).Should().Be(ListenEnd.None);
        for (int word = 1; word <= 4; word++) Play(ends, 0.51, -25, word).Should().Be(ListenEnd.None);
        Play(ends, 5, -60, 4).Should().Be(ListenEnd.Finished);
        ends.Elapsed.TotalSeconds.Should().BeInRange(3.6, 3.9, "nói xong 1,2 giây thì dừng");
    }

    [Fact]
    public void WaitsThroughAPauseInTheMiddle()
    {
        var ends = new SpeechEndpointer(TimeSpan.FromSeconds(12));
        Play(ends, 0.5, -60, 0);
        Play(ends, 0.6, -25, 1);
        Play(ends, 0.4, -25, 2);
        Play(ends, 1, -60, 2).Should().Be(ListenEnd.None, "người mới học hay ngừng để nghĩ");
        Play(ends, 0.3, -25, 2).Should().Be(ListenEnd.None, "máy cần một lúc mới nhận ra chữ kế tiếp");
        Play(ends, 0.7, -25, 4).Should().Be(ListenEnd.None);
    }

    [Theory]
    [InlineData(-60)]
    [InlineData(-45)]
    public void SilenceOrSteadyNoise_IsNotSpeech(double level)
    {
        var ends = new SpeechEndpointer(TimeSpan.FromSeconds(12));
        Play(ends, 20, level, 0).Should().Be(ListenEnd.Silence);
        ends.HeardVoice.Should().BeFalse();
        ends.Elapsed.TotalSeconds.Should().BeApproximately(12, 0.1);
    }

    [Fact]
    public void NoisyRoom_StopsWhenNoMoreWordsCome()
    {
        var ends = new SpeechEndpointer(TimeSpan.FromSeconds(12));
        Play(ends, 1, -30, 0);
        Play(ends, 1, -22, 3);
        Play(ends, 8, -30, 3).Should().Be(ListenEnd.Finished);
        ends.Elapsed.TotalSeconds.Should().BeLessThan(4.5);
    }

    [Fact]
    public void AClick_IsNotSpeech()
    {
        var ends = new SpeechEndpointer(TimeSpan.FromSeconds(3));
        Play(ends, 0.5, -60, 0);
        ends.Push(-20, Frame, 0);
        Play(ends, 5, -60, 0).Should().Be(ListenEnd.Silence);
    }

    [Fact]
    public void NonstopTalk_EndsAtTheLimit()
    {
        var ends = new SpeechEndpointer(TimeSpan.FromSeconds(3));
        var end = ListenEnd.None;
        for (int i = 0; end == ListenEnd.None; i++) end = ends.Push(-25, Frame, i / 10);
        end.Should().Be(ListenEnd.TimeUp);
    }

    [Fact]
    public void Decibels_And_Meter()
    {
        SpeechEndpointer.Decibels(new short[480]).Should().Be(-75);
        SpeechEndpointer.Decibels(Enumerable.Repeat(short.MaxValue, 480).ToArray()).Should().BeApproximately(0, 0.01);
        SpeechEndpointer.Meter(-90).Should().Be(0.05);
        SpeechEndpointer.Meter(0).Should().Be(1);
    }

    [Fact]
    public void Listening_StopsEverySound_AndEndsOnce()
    {
        var gate = new SoundGate();
        int stopped = 0, listening = 0;
        gate.Muted += () => stopped++;
        gate.ListeningStarted += () => listening++;
        var first = gate.Listen();
        (gate.IsListening, gate.IsMuted, stopped, listening).Should().Be((true, true, 1, 1));
        first.Dispose();
        first.Dispose();
        (gate.IsListening, gate.IsMuted).Should().Be((false, false));
        using (gate.Hold()) (gate.IsListening, gate.IsMuted).Should().Be((false, true), "nghe giọng mẫu thì không tính là micro đang mở");
    }

    [Fact]
    public void Minimizing_TellsTheMicrophoneToClose()
    {
        var gate = new SoundGate();
        int closed = 0;
        gate.WentToBackground += () => closed++;
        gate.SetAppActive(true);
        closed.Should().Be(0);
        gate.SetAppActive(false);
        (closed, gate.IsBackground).Should().Be((1, true));
    }

    [Fact]
    public void TheMicrophoneWaitsForTheStartSound_ButNeverLong()
    {
        var gate = new SoundGate();
        gate.MillisecondsUntilQuiet(1000).Should().Be(0);
        gate.NotePlaying(300, 1000);
        gate.NotePlaying(50, 1000);
        gate.MillisecondsUntilQuiet(1100).Should().Be(200);
        gate.MillisecondsUntilQuiet(5000).Should().Be(0);
        gate.NotePlaying(60_000, 5000);
        gate.MillisecondsUntilQuiet(5000).Should().Be(600);
    }

    [Fact]
    public void HeardAs_OffersEveryWordEqually()
    {
        foreach (var set in HeardAs.Sets)
        {
            var choices = HeardAs.Choices(set);
            choices.Should().HaveCount(set.Words.Count * 2);
            foreach (var word in set.Words) choices.Should().Contain([word.Word, $"the word is {word.Word}"]);
        }
    }

    [Fact]
    public void HeardAs_AWordOutsideTheSet_IsWrong_AndReadsAsVietnamese()
    {
        var set = HeardAs.Sets[0];
        var verdict = HeardAs.Judge(set, set.Words[0], ["the word is [unk]"]);
        verdict.Result.Should().NotBe(HeardResult.Right);
        verdict.Text.Should().NotContain("[unk]").And.Contain("một từ khác");
    }
}
