using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Wardrobe.Core.Entities;

namespace Wardrobe.Infrastructure.Security;

/// <summary>Use the framework hasher, including the missing-owner path; never log supplied passwords.</summary>
public sealed class OwnerPasswordVerifier
{
    private readonly IPasswordHasher<Owner> hasher;
    private readonly Owner dummy;

    public OwnerPasswordVerifier(IPasswordHasher<Owner> hasher)
    {
        this.hasher = hasher;
        dummy = new Owner { DisplayName = "Unavailable", PasswordHash = "" };
        dummy.PasswordHash = hasher.HashPassword(dummy, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    }

    public PasswordVerificationResult Verify(Owner? owner, string password)
    {
        var target = owner is { PasswordHash.Length: > 0 } ? owner : dummy;
        var result = hasher.VerifyHashedPassword(target, target.PasswordHash, password);
        return ReferenceEquals(target, dummy) ? PasswordVerificationResult.Failed : result;
    }
}
