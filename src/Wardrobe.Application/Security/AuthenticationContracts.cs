namespace Wardrobe.Application.Security;

public interface ICurrentOwner
{
    Guid? OwnerId { get; }
}

public sealed record OwnerSummary(Guid Id, string DisplayName, string TimeZoneId, string CurrencyCode);
public sealed record AuthenticatedOwner(OwnerSummary Owner, Guid SessionId, DateTime ExpiresUtc);
public sealed record ValidatedSession(OwnerSummary Owner, DateTime ExpiresUtc, bool RenewCookie);

public interface IOwnerAuthentication
{
    Task<AuthenticatedOwner?> SignInAsync(string password, CancellationToken cancellationToken);
    Task<ValidatedSession?> ValidateSessionAsync(Guid ownerId, Guid sessionId, CancellationToken cancellationToken);
    Task SignOutAsync(Guid ownerId, Guid sessionId, CancellationToken cancellationToken);
}

public sealed record OwnerAuthenticationOptions(int IdleMinutes = 30, int LoginAttempts = 5, int LoginWindowSeconds = 60);

public sealed class OwnerSetupRequiredException() : Exception("Local owner setup is required.") { }
public sealed class OwnerAlreadyConfiguredException() : Exception("A local owner already exists. Use owner reset-password.") { }
