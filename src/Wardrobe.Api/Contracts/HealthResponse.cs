namespace Wardrobe.Api.Contracts;

/// <summary>Process liveness only, without dependency, owner, or configuration details.</summary>
public sealed record HealthResponse(string Status);
