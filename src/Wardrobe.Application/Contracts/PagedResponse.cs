namespace Wardrobe.Application.Contracts;

/// <summary>Shared response envelope; enforce page sizes in the owning use case.</summary>
public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);
