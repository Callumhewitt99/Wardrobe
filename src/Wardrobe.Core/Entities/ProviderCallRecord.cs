namespace Wardrobe.Core.Entities;

/// <summary>Usage metadata only; never store requests, image data, or raw responses here.</summary>
public sealed class ProviderCallRecord : IOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid? JobId { get; set; }
    public required string ProviderName { get; set; }
    public string? ModelId { get; set; }
    public bool IsExternal { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? CompletedUtc { get; set; }
    public long? DurationMilliseconds { get; set; }
    public long? InputTokens { get; set; }
    public long? OutputTokens { get; set; }
    public string? SafeErrorCode { get; set; }
}
