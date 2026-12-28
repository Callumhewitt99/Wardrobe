using System.ComponentModel.DataAnnotations;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;

namespace Wardrobe.Api.Contracts;

public sealed class ClothingQueryRequest
{
    [StringLength(200)] public string? Search { get; init; }
    public ClothingCategory? Category { get; init; }
    public Colour? Colour { get; init; }
    public Formality? Formality { get; init; }
    public Season? Season { get; init; }
    public Availability? Availability { get; init; }
    public ReviewState? ReviewState { get; init; }
    public bool IncludeArchived { get; init; }
    public bool FavouritesOnly { get; init; }
    [Range(1, 1_000_000)] public int Page { get; init; } = 1;
    [Range(1, 100)] public int PageSize { get; init; } = 24;

    public ClothingQuery ToQuery() => new(Search, Category, Colour, Formality, Season,
        Availability, ReviewState, IncludeArchived, Page, PageSize, FavouritesOnly);
}

public sealed class UploadClothingRequest
{
    [Required] public IFormFile? Image { get; init; }
    [StringLength(160)] public string? Name { get; init; }
}

public sealed record RetryClothingJobRequest([property: Required] ProcessingOperation? Operation);
