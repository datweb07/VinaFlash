using FluentAssertions;
using VinaFlash.Application.Learner.Capture;

namespace VinaFlash.Tests.Unit;

/// <summary>Bắt chữ ở mọi nơi: tách đúng từ và giữ đúng câu chứa từ, dù chữ chép ở app khác lộn xộn thế nào.</summary>
public sealed class CaptureTests
{
    [Fact]
    public void OneWord_HasNoSentence() => CaptureText.Words("deadline").Should().Equal(("deadline", ""));

    [Fact]
    public void EachWord_KeepsItsOwnSentence_WithoutRepeats()
    {
        var words = CaptureText.Words(CaptureText.Clean("The  deadline\r\nis Friday. Please send the report!"));
        words.Should().Contain(("deadline", "The deadline is Friday.")).And.Contain(("report", "Please send the report!"));
        words.Count(w => w.Word == "the").Should().Be(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("12345 !!! ---")]
    [InlineData("https://vinaflash.example a@b.example")]
    public void Junk_GivesNothing(string? raw) => CaptureText.Words(CaptureText.Clean(raw)).Should().BeEmpty();

    [Fact]
    public void Vietnamese_IsNotTakenAsEnglish() => CaptureText.Words("Tiếng Việt rất đẹp").Should().BeEmpty();

    [Fact]
    public void LongText_IsCut_AndTheWordStaysInItsSentence()
    {
        string text = CaptureText.Clean(string.Concat(Enumerable.Repeat("filler ", 60)) + "deadline " + string.Concat(Enumerable.Repeat("padding ", 200)));
        text.Length.Should().BeLessThanOrEqualTo(CaptureText.MaxLength);
        var hit = CaptureText.Words(text).Single(w => w.Word == "deadline");
        hit.Sentence.Length.Should().BeLessThanOrEqualTo(CaptureText.MaxSentence);
        hit.Sentence.Should().Contain("deadline");
    }
}
