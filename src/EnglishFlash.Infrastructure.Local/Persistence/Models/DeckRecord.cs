using EnglishFlash.Domain.Entities;
using SQLite;

namespace EnglishFlash.Infrastructure.Local.Persistence.Models;

[Table("decks")]
internal sealed class DeckRecord
{
    [PrimaryKey]
    public Guid Id { get; set; }

    [Indexed]
    public Guid? UserId { get; set; }

    [NotNull]
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }
    public int DailyNewCardLimit { get; set; }

    public DateTime CreatedAt { get; set; }

    [Indexed]
    public DateTime UpdatedAt { get; set; }

    [Indexed]
    public bool IsDeleted { get; set; }

    public Deck ToDomain() => new()
    {
        Id = Id,
        UserId = UserId,
        Name = Name,
        Description = Description,
        DailyNewCardLimit = DailyNewCardLimit,
        CreatedAt = DateTime.SpecifyKind(CreatedAt, DateTimeKind.Utc),
        UpdatedAt = DateTime.SpecifyKind(UpdatedAt, DateTimeKind.Utc),
        IsDeleted = IsDeleted
    };

    public static DeckRecord FromDomain(Deck deck) => new()
    {
        Id = deck.Id,
        UserId = deck.UserId,
        Name = deck.Name,
        Description = deck.Description,
        DailyNewCardLimit = deck.DailyNewCardLimit,
        CreatedAt = deck.CreatedAt.ToUniversalTime(),
        UpdatedAt = deck.UpdatedAt.ToUniversalTime(),
        IsDeleted = deck.IsDeleted
    };
}
