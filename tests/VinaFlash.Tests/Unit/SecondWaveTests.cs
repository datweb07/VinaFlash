using FluentAssertions;
using VinaFlash.Application.Learner.Comeback;
using VinaFlash.Application.Learner.Ear;
using VinaFlash.Application.Learner.Heard;
using VinaFlash.Application.Learner.Voice;

namespace VinaFlash.Tests.Unit;

/// <summary>Đợt hai: Máy nghe bạn thành gì, Tai thật, Trở lại, Hộp giọng nói.</summary>
public sealed class SecondWaveTests
{
    private static readonly HeardSet Nine = HeardAs.Find("nine")!;
    private static HeardWord Knife => Nine.Words.Single(w => w.Word == "knife");

    [Fact]
    public void HeardSets_AreEnough_AndNoWordSoundsLikeAnotherInItsSet()
    {
        HeardAs.Sets.Count.Should().BeGreaterThanOrEqualTo(20);
        HeardAs.Sets.Select(s => s.Id).Should().OnlyHaveUniqueItems();
        foreach (var set in HeardAs.Sets)
        {
            set.Words.Count.Should().BeInRange(3, 5, set.Id);
            set.Words.SelectMany(w => w.Same.Append(w.Word)).Should().OnlyHaveUniqueItems(set.Id);
        }
    }

    [Theory]
    [InlineData("the word is knife", HeardResult.Right)]
    [InlineData("knife", HeardResult.Right)]
    [InlineData("The word is nice", HeardResult.Other)]
    [InlineData("the word is", HeardResult.Unclear)]
    [InlineData("", HeardResult.Unclear)]
    public void Judge_ReadsWhatTheMachineWrote(string heard, HeardResult expected) => HeardAs.Judge(Nine, Knife, [heard]).Result.Should().Be(expected);

    [Fact]
    public void Judge_NamesTheMistake_AndSeesHesitation()
    {
        var verdict = HeardAs.Judge(Nine, Knife, ["the word is night", "the word is knife"]);
        verdict.Result.Should().Be(HeardResult.Near);
        verdict.Mistaken!.Word.Should().Be("night");
        verdict.Text.Should().Be("the word is night");
        HeardAs.Judge(Nine, Nine.Words[0], ["The word is 9."]).Result.Should().Be(HeardResult.Right);
    }

    [Fact]
    public void Judge_TheWordItself_IsNotFoundInTheCarrier()
    {
        var set = HeardAs.Find("world")!;
        var word = set.Words.Single(w => w.Word == "word");
        HeardAs.Judge(set, word, ["the word is work"]).Result.Should().Be(HeardResult.Other);
        HeardAs.Judge(set, word, ["the word is word"]).Result.Should().Be(HeardResult.Right);
    }

    [Fact]
    public void Ear_FortyLines_EachWithDistinctChoices()
    {
        RealEar.All.Count.Should().BeGreaterThanOrEqualTo(40);
        RealEar.All.Select(l => l.Id).Should().OnlyHaveUniqueItems();
        RealEar.All.Should().OnlyContain(l => l.Clear != l.Fast && l.Note.Length > 0 && !l.Others.Contains(l.Meaning) && l.Others[0] != l.Others[1]);
    }

    [Fact]
    public void Ear_ClimbsAfterTwoRight_AndDropsOneAfterAMistake()
    {
        var round = new EarRound([EarLevel.Clear, EarLevel.Normal, EarLevel.Linked, EarLevel.Noisy], EarLevel.Clear);
        for (int i = 0; i < 6; i++) round.Answer(true);
        round.Level.Should().Be(EarLevel.Noisy);
        round.Answer(false);
        round.Level.Should().Be(EarLevel.Linked, "máy không có giọng vùng khác thì bậc đó không tồn tại");
        for (int i = 0; i < 9; i++) round.Answer(false);
        round.Level.Should().Be(EarLevel.Clear);
    }

    [Fact]
    public void Ear_SaysNothingUntilThereIsEnough()
    {
        var progress = new EarProgress();
        progress.Best.Should().BeNull();
        for (int i = 0; i < 3; i++) progress = progress.After(EarLevel.Linked, "a" + i, true).After(EarLevel.Noisy, "b" + i, i == 0);
        progress.Best.Should().Be(EarLevel.Linked);
        progress.Worst.Should().Be(EarLevel.Noisy);
        RealEar.Pick(progress with { Seen = [RealEar.All[0].Id] }, new Random(1)).Should().HaveCount(10).And.NotContain(RealEar.All[0]);
    }

    [Fact]
    public void CafeNoise_IsAPlayableWave()
    {
        byte[] wave = RealEar.CafeNoise(3, 1);
        wave.Length.Should().Be(44 + 3 * 22050 * 2);
        System.Text.Encoding.ASCII.GetString(wave, 0, 4).Should().Be("RIFF");
        BitConverter.ToInt32(wave, 40).Should().Be(wave.Length - 44);
        Enumerable.Range(0, 3 * 22050).Select(i => Math.Abs((int)BitConverter.ToInt16(wave, 44 + i * 2))).Average().Should().BeGreaterThan(500);
    }

    [Fact]
    public void Spread_NeverGivesMoreThanTwentyADay_AndNeverPullsForward()
    {
        var now = new DateTime(2027, 3, 1, 3, 0, 0, DateTimeKind.Utc);
        var random = new Random(3);
        var cards = Enumerable.Range(0, 200).Select(i => (Id: Guid.NewGuid(), Due: now.AddDays(-random.Next(60)))).Concat(Enumerable.Range(0, 60).Select(i => (Id: Guid.NewGuid(), Due: now.AddDays(random.Next(1, 9) + 0.5)))).ToList();
        var moved = ComebackPlan.Spread(cards, now);
        var after = cards.Select(c => (c.Due, New: moved.TryGetValue(c.Id, out var at) ? at : c.Due)).ToList();
        after.GroupBy(c => Math.Max(0, (int)Math.Floor((c.New - now).TotalDays))).Should().OnlyContain(g => g.Count() <= ComebackPlan.PerDay);
        after.Should().OnlyContain(c => c.New >= c.Due);
        ComebackPlan.Spread(cards.Take(15), now).Should().BeEmpty();
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Away_StartsAtSevenDays(int days, bool away) => ComebackPlan.IsAway(new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1).AddDays(days)).Should().Be(away);

    [Theory]
    [InlineData(5, null, 25)]
    [InlineData(30, 30, null)]
    [InlineData(95, 90, null)]
    public void VoiceBox_AsksAtTheRightDays(int days, int? due, int? wait)
    {
        var first = new VoiceClip(0, "2027-01-01", "a");
        VoiceBox.Due([], first.Date).Should().Be(0);
        VoiceBox.Due([first], first.Date.AddDays(days)).Should().Be(due);
        VoiceBox.DaysToNext([first], first.Date.AddDays(days)).Should().Be(wait);
        VoiceBox.Due([first, new(90, "2027-04-05", "c")], first.Date.AddDays(200)).Should().BeNull();
    }
}
