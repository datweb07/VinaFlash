using EnglishFlash.Domain.Entities;
using EnglishFlash.Domain.Enums;
using SQLite;

namespace EnglishFlash.Infrastructure.Local.Persistence.Models;

[Table("review_logs")]
internal sealed class ReviewLogRecord
{
    [PrimaryKey]
    public Guid Id { get; set; }

    [Indexed]
    public Guid CardId { get; set; }

    [Indexed]
    public Guid? UserId { get; set; }

    public int Rating { get; set; }
    public int PreviousIntervalDays { get; set; }
    public int NewIntervalDays { get; set; }
    public double NewEaseFactor { get; set; }

    [Indexed]
    public DateTime ReviewedAt { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    [Indexed]
    public bool IsDeleted { get; set; }

    public ReviewLog ToDomain() => new()
    {
        Id = Id,
        CardId = CardId,
        UserId = UserId,
        Rating = (ReviewRating)Rating,
        PreviousIntervalDays = PreviousIntervalDays,
        NewIntervalDays = NewIntervalDays,
        NewEaseFactor = NewEaseFactor,
        ReviewedAt = DateTime.SpecifyKind(ReviewedAt, DateTimeKind.Utc),
        CreatedAt = DateTime.SpecifyKind(CreatedAt, DateTimeKind.Utc),
        UpdatedAt = DateTime.SpecifyKind(UpdatedAt, DateTimeKind.Utc),
        IsDeleted = IsDeleted
    };

    public static ReviewLogRecord FromDomain(ReviewLog log) => new()
    {
        Id = log.Id,
        CardId = log.CardId,
        UserId = log.UserId,
        Rating = (int)log.Rating,
        PreviousIntervalDays = log.PreviousIntervalDays,
        NewIntervalDays = log.NewIntervalDays,
        NewEaseFactor = log.NewEaseFactor,
        ReviewedAt = log.ReviewedAt.ToUniversalTime(),
        CreatedAt = log.CreatedAt.ToUniversalTime(),
        UpdatedAt = log.UpdatedAt.ToUniversalTime(),
        IsDeleted = log.IsDeleted
    };
}
