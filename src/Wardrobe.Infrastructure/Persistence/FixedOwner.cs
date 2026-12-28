using Wardrobe.Application.Security;

namespace Wardrobe.Infrastructure.Persistence;

// Used only by infrastructure after resolving an owner from a leased durable job.
internal sealed class FixedOwner(Guid? ownerId) : ICurrentOwner
{
    public Guid? OwnerId { get; } = ownerId;
}
