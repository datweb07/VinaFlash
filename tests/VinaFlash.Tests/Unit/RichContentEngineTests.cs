using FluentAssertions;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.RichContent;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class RichContentEngineTests
{
    [Fact]
    public void TokenizeSentence_ShouldSplitWordsAndPunctuationCleanly()
    {
        var tokens = TapToTranslateTokenizer.TokenizeSentence("I don't drink coffee, thanks!");

        tokens.Where(t => t.IsWord).Select(t => t.LookupKey)
            .Should().Equal("i", "don't", "drink", "coffee", "thanks");
        tokens.Should().Contain(t => !t.IsWord && t.DisplayText == ",");
        tokens.Should().Contain(t => !t.IsWord && t.DisplayText == "!");
    }

    [Fact]
    public void SplitForReading_KeepsPunctuationAndNumbers_ButLooksUpBareWords()
    {
        const string line = "Good morning! Don't be late: it's 7:30.";
        var tokens = TapToTranslateTokenizer.SplitForReading(line);

        string.Join(' ', tokens.Select(t => t.DisplayText)).Should().Be(line);
        tokens.Where(t => t.IsWord).Select(t => t.LookupKey)
            .Should().Equal("good", "morning", "don't", "be", "late", "it's");
        TapToTranslateTokenizer.SplitForReading(null).Should().BeEmpty();
    }

    [Fact]
    public void LookupWord_ShouldResolveExactAndInflectedForms()
    {
        var dict = new Dictionary<string, DictionaryLookupDto>(StringComparer.OrdinalIgnoreCase)
        {
            ["coffee"] = new("coffee", "/ˈkɒfi/", "noun", "cà phê", null, null, CefrLevel.A1),
            ["ticket"] = new("ticket", "/ˈtɪkɪt/", "noun", "vé", null, null, CefrLevel.A1),
            ["work"] = new("work", "/wɜːk/", "verb", "làm việc", null, null, CefrLevel.A1),
            ["order"] = new("order", "/ˈɔːdər/", "verb", "đặt món", null, null, CefrLevel.A2),
            ["story"] = new("story", "/ˈstɔːri/", "noun", "câu chuyện", null, null, CefrLevel.A1)
        };

        TapToTranslateTokenizer.LookupWord("Coffee,", dict)!.MeaningVi.Should().Be("cà phê");
        TapToTranslateTokenizer.LookupWord("tickets", dict)!.MeaningVi.Should().Be("vé");
        TapToTranslateTokenizer.LookupWord("working", dict)!.MeaningVi.Should().Be("làm việc");
        TapToTranslateTokenizer.LookupWord("ordered", dict)!.MeaningVi.Should().Be("đặt món");
        TapToTranslateTokenizer.LookupWord("stories", dict)!.MeaningVi.Should().Be("câu chuyện");
    }

    [Fact]
    public void NewExercisePayloads_ShouldGradeMultipleAcceptedAnswersViaSharedGrader()
    {
        var grader = new AnswerGradingService();
        var errorPayload = new ErrorCorrectionPayload(
            IncorrectSentence: "She go to work every day.",
            WrongSegment: "go",
            AcceptedCorrections: ["She goes to work every day.", "goes"],
            HintVi: "Chủ ngữ She ở thì hiện tại đơn.");

        grader.GradeTextAnswer("She goes to work every day", errorPayload.AcceptedCorrections).IsAccepted.Should().BeTrue();
        grader.GradeTextAnswer("goes", errorPayload.AcceptedCorrections).IsAccepted.Should().BeTrue();

        var guidedPayload = new GuidedTranslationPayload(
            SourceTextVi: "Tôi muốn một ly cà phê sữa đá.",
            HintWordsEn: ["would like", "iced milk coffee"],
            AcceptedAnswers: ["I would like an iced milk coffee.", "I'd like an iced milk coffee."]);

        grader.GradeTextAnswer("I'd like an iced milk coffee", guidedPayload.AcceptedAnswers).IsAccepted.Should().BeTrue();
    }

    [Fact]
    public void FormatPackSize_ShouldFormatBytesKbAndMb()
    {
        TapToTranslateTokenizer.FormatPackSize(512).Should().Be("512 B");
        TapToTranslateTokenizer.FormatPackSize(20_480).Should().Be("20.0 KB");
        TapToTranslateTokenizer.FormatPackSize(2_621_440).Should().Be("2.50 MB");
    }
}
