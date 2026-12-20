using EnglishFlash.Domain.Entities;
using SQLite;

namespace EnglishFlash.Infrastructure.Local.Persistence.Models;

[Table("cards")]
internal sealed class CardRecord
{
    [PrimaryKey]
    public Guid Id { get; set; }

    [Indexed]
    public Guid DeckId { get; set; }

    [NotNull]
    public string FrontText { get; set; } = string.Empty;

    [NotNull]
    public string BackText { get; set; } = string.Empty;

    public string? Phonetic { get; set; }
    public string? ExampleSentence { get; set; }
    public string? Notes { get; set; }

    public int RepetitionCount { get; set; }
    public int IntervalDays { get; set; }
    public double EaseFactor { get; set; }

    [Indexed]
    public DateTime? NextReviewAt { get; set; }

    public DateTime? LastReviewedAt { get; set; }

    public DateTime CreatedAt { get; set; }

    [Indexed]
    public DateTime UpdatedAt { get; set; }

    [Indexed]
    public bool IsDeleted { get; set; }

    public Card ToDomain() => new()
    {
        Id = Id,
        DeckId = DeckId,
        FrontText = FrontText,
        BackText = BackText,
        Phonetic = Phonetic,
        ExampleSentence = ExampleSentence,
        Notes = Notes,
        RepetitionCount = RepetitionCount,
        IntervalDays = IntervalDays,
        EaseFactor = EaseFactor,
        NextReviewAt = NextReviewAt.HasValue ? DateTime.SpecifyKind(NextReviewAt.Value, DateTimeKind.Utc) : null,
        LastReviewedAt = LastReviewedAt.HasValue ? DateTime.SpecifyKind(LastReviewedAt.Value, DateTimeKind.Utc) : null,
        CreatedAt = DateTime.SpecifyKind(CreatedAt, DateTimeKind.Utc),
        UpdatedAt = DateTime.SpecifyKind(UpdatedAt, DateTimeKind.Utc),
        IsDeleted = IsDeleted
    };

    public static CardRecord FromDomain(Card card) => new()
    {
        Id = card.Id,
        DeckId = card.DeckId,
        FrontText = card.FrontText,
        BackText = card.BackText,
        Phonetic = card.Phonetic,
        ExampleSentence = card.ExampleSentence,
        Notes = card.Notes,
        RepetitionCount = card.RepetitionCount,
        IntervalDays = card.IntervalDays,
        EaseFactor = card.EaseFactor,
        NextReviewAt = card.NextReviewAt?.ToUniversalTime(),
        LastReviewedAt = card.LastReviewedAt?.ToUniversalTime(),
        CreatedAt = card.CreatedAt.ToUniversalTime(),
        UpdatedAt = card.UpdatedAt.ToUniversalTime(),
        IsDeleted = card.IsDeleted
    };
}
