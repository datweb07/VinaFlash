namespace VinaFlash.Infrastructure.Server.Persistence;

public enum RestrictedBehavior
{
    GiftSending = 0,
    Friendships = 1,
    Nudges = 2,
    Reactions = 3,
    Purchases = 4,
    Ai = 5
}

public sealed class UserBehaviorRestriction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public RestrictedBehavior Behavior { get; set; }
    public string Reason { get; set; } = "";
    public DateTime StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public Guid CreatedByAdminId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public Guid? RevokedByAdminId { get; set; }
    public string? RevokeReason { get; set; }
    public Guid? RevokeIdempotencyKey { get; set; }
    // A nullable slot keeps one current rule per behavior without losing expired history.
    public int? ActiveSlot { get; set; } = 1;
}
