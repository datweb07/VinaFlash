using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Validators;
using FluentAssertions;

namespace EnglishFlash.Tests.Unit;

public class ValidatorsTests
{
    [Fact]
    public void CreateDeckRequestValidator_RejectsEmptyNameAndOutOfRangeLimit()
    {
        var validator = new CreateDeckRequestValidator();
        var invalidRequest = new CreateDeckRequest(Name: "", Description: null, DailyNewCardLimit: 0);

        var result = validator.Validate(invalidRequest);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateDeckRequest.Name));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateDeckRequest.DailyNewCardLimit));
    }

    [Fact]
    public void CreateCardRequestValidator_AcceptsValidRequest()
    {
        var validator = new CreateCardRequestValidator();
        var validRequest = new CreateCardRequest(
            DeckId: Guid.NewGuid(),
            FrontText: "ubiquitous",
            BackText: "có mặt ở khắp mọi nơi",
            Phonetic: "/juːˈbɪk.wɪ.təs/",
            ExampleSentence: "Smartphones have become ubiquitous in modern life.",
            Notes: "C1 vocabulary");

        var result = validator.Validate(validRequest);

        result.IsValid.Should().BeTrue();
    }
}
