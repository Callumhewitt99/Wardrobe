using System.Security.Claims;
using Wardrobe.Application.Security;

namespace Wardrobe.Api.Security;

public static class OwnerClaims
{
    public const string SessionId = "wardrobe:session_id";
}

public sealed class CurrentOwner(IHttpContextAccessor accessor) : ICurrentOwner
{
    public Guid? OwnerId => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user &&
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var ownerId) ? ownerId : null;
}
