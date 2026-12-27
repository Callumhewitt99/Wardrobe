namespace Wardrobe.Core.Entities;

public interface IOwnedEntity
{
    Guid OwnerId { get; set; }
}

public interface IVersionedEntity
{
    long Version { get; set; }
}
