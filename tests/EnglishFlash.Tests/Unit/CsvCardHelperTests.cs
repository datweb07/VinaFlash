using EnglishFlash.Application.Services;
using EnglishFlash.Domain.Entities;
using FluentAssertions;

namespace EnglishFlash.Tests.Unit;

public class CsvCardHelperTests
{
    private readonly DateTime _now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ExportAndParse_RoundTripsCommasQuotesAndVietnameseCharacters()
    {
        var deckId = Guid.NewGuid();
        var originalCards = new[]
        {
            new Card
            {
                DeckId = deckId,
                FrontText = "resilient",
                BackText = "kiên cường, có khả năng phục hồi",
                Phonetic = "/rɪˈzɪl.jənt/",
                ExampleSentence = "She said, \"Stay resilient, always.\"",
                Notes = "IELTS C1"
            },
            new Card
            {
                DeckId = deckId,
                FrontText = "pragmatic",
                BackText = "thực tế",
                Phonetic = null,
                ExampleSentence = null,
                Notes = null
            }
        };

        var csv = CsvCardHelper.ExportToCsv(originalCards);
        var (parsed, errors) = CsvCardHelper.ParseFromCsv(csv, deckId, _now);

        errors.Should().BeEmpty();
        parsed.Should().HaveCount(2);
        parsed[0].FrontText.Should().Be("resilient");
        parsed[0].BackText.Should().Be("kiên cường, có khả năng phục hồi");
        parsed[0].ExampleSentence.Should().Be("She said, \"Stay resilient, always.\"");
        parsed[1].FrontText.Should().Be("pragmatic");
        parsed[1].Phonetic.Should().BeNull();
    }

    [Fact]
    public void ParseFromCsv_ReportsInvalidRowsWhileImportingValidOnes()
    {
        var csv = """
                  FrontText,BackText,Phonetic,ExampleSentence,Notes
                  ubiquitous,có mặt ở khắp nơi,/juːˈbɪk.wɪ.təs/,,
                  ,thiếu mặt trước,,,
                  missing_meaning_only
                  """;

        var (parsed, errors) = CsvCardHelper.ParseFromCsv(csv, Guid.NewGuid(), _now);

        parsed.Should().ContainSingle().Which.FrontText.Should().Be("ubiquitous");
        errors.Should().HaveCount(2);
    }
}
