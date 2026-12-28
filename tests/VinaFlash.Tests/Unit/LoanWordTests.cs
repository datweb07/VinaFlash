using FluentAssertions;
using VinaFlash.Application.Learner.First;

namespace VinaFlash.Tests.Unit;

/// <summary>Phút đầu tiên: đủ từ, không lặp, và từ gốc Pháp không lọt vào.</summary>
public sealed class LoanWordTests
{
    [Fact]
    public void ThereAreEnoughWords_NoRepeats()
    {
        LoanWords.All.Count.Should().BeGreaterThanOrEqualTo(150);
        LoanWords.All.Select(w => w.Word.ToLowerInvariant()).Should().OnlyHaveUniqueItems();
        LoanWords.All.Should().OnlyContain(w => w.Meaning.Length > 0);
        LoanWords.FalseFriends.Count.Should().BeGreaterThanOrEqualTo(8);
    }

    [Fact]
    public void FrenchWords_AndFalseFriends_AreKeptOut() =>
        LoanWords.All.Select(w => w.Word).Should().NotIntersectWith(
            [.. LoanWords.FalseFriends.Select(f => f.Said), "ga", "menu", "buffet", "salon", "radio", "cinema", "sandal", "chocolate", "café", "bus", "album", "piano", "guitar", "robot", "visa"]);

    [Fact]
    public void WordsToHear_ComeFromWhatThePersonKnows_AndAreAlwaysThree()
    {
        LoanWords.ToHear(new HashSet<string> { "deal", "gym" }).Select(w => w.Word).Should().StartWith(["gym", "deal"]).And.HaveCount(3);
        LoanWords.ToHear(new HashSet<string>()).Should().HaveCount(3);
    }
}
