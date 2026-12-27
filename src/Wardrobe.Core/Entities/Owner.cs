namespace Wardrobe.Core.Entities;

public sealed class Owner : IVersionedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int SingletonKey { get; set; } = 1;
    public required string DisplayName { get; set; }
    public required string PasswordHash { get; set; }
    public Guid SecurityStamp { get; set; } = Guid.NewGuid();
    public DateTime CreatedUtc { get; set; }
    public string TimeZoneId { get; set; } = "Europe/London";
    public string CurrencyCode { get; set; } = "GBP";
    public Formality DefaultDressPreference { get; set; } = Formality.Unknown;
    public List<Colour> PreferredColours { get; set; } = [];
    public List<Colour> DislikedColours { get; set; } = [];
    public bool AllowClothingReuse { get; set; } = true;
    public long Version { get; set; } = 1;
}

/// <summary>Revocable server-side session; only its opaque ID is included in the protected cookie.</summary>
public sealed class OwnerSession : IOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public Guid SecurityStamp { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
}
