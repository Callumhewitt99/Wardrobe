using System.ComponentModel.DataAnnotations;

namespace Wardrobe.Application.Contracts;

/// <summary>Application-managed concurrency token for future aggregate writes.</summary>
public sealed record ExpectedVersionRequest([property: Range(1, long.MaxValue)] long ExpectedVersion);
