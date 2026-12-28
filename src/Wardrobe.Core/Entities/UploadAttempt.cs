namespace Wardrobe.Core.Entities;

public sealed class UploadAttempt : IOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public required string RequestHash { get; set; }
    public Guid? ItemId { get; set; }
    public Guid? LeaseToken { get; set; }
    public DateTime? LeaseUntilUtc { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
}
