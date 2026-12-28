using FluentAssertions;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Learner.Pair;

namespace VinaFlash.Tests.Unit;

/// <summary>Đợt ba: Hai người một máy và Bí thì chen tiếng Việt.</summary>
public sealed class ThirdWaveTests
{
    [Fact]
    public void PairRound_FourPictures_EachOneDetailAway()
    {
        for (int seed = 0; seed < 300; seed++)
        {
            var (options, answer) = PairGame.Round(new Random(seed));
            options.Should().HaveCount(4).And.OnlyHaveUniqueItems();
            foreach (var other in options.Where((_, i) => i != answer))
                Enumerable.Range(0, PairGame.Parts.Count).Count(p => other[p] != options[answer][p]).Should().Be(1);
        }

        PairGame.English(PairGame.Parts[2], 1).Should().Be("The tree is on the right.");
    }

    [Theory]
    [InlineData("Can you giúp me with cái hộp này?", true)]
    [InlineData("I want to mua a coffee", false)]
    [InlineData("I'd like a coffee at the café, please.", false)]
    [InlineData("đẹp", true)]
    [InlineData("", false)]
    public void Vietnamese_IsSeenByItsMarks(string text, bool mixed) => MixedText.HasVietnamese(text).Should().Be(mixed);

    [Fact]
    public async Task MixedTurn_GivesAFullSentence_AndTheMissingWords()
    {
        var scenario = AiTutorPolicyAndGuardEngine.GetScenarios()[0];
        const string text = "Can you giúp me with cái hộp này?";
        string prompt = AiTutorPolicyAndGuardEngine.BuildSafeSystemPrompt(scenario, "A2", null, mixed: true);
        AiTutorPolicyAndGuardEngine.BuildSafeSystemPrompt(scenario, "A2").Should().NotContain("THIS TURN");
        var answer = await new FakeAiTutorProvider().GenerateReplyAsync(new AiTutorProviderRequest(prompt, scenario, "A2", [], text));
        var (reply, notes) = AiTutorPolicyAndGuardEngine.Unpack(answer.ReplyEn);
        reply.Should().NotContain("FIX").And.NotBeEmpty();
        notes.Correction!.SuggestedPhrase.Should().Be("Can you help me with this box?");
        notes.Words!.Select(w => w.Word).Should().Equal("help", "box");
    }
}
