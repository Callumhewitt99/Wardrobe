using Microsoft.EntityFrameworkCore;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Recognition;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Wardrobe;

namespace Wardrobe.Infrastructure.Recognition;

public sealed class ClothingRecognition(WardrobeDbContext database, IClothingCatalog catalog,
    IClothingVisionProvider provider, TimeProvider timeProvider) : IClothingRecognition
{
    public VisionProviderStatus Status => provider.Status;

    public async Task<IReadOnlyList<ClothingSuggestionSummary>> ListAsync(Guid itemId, CancellationToken cancellationToken)
    {
        var version = await database.ClothingItems.AsNoTracking().Where(row => row.Id == itemId)
            .Select(row => (long?)row.Version).SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();
        var rows = await database.ClothingSuggestions.AsNoTracking().Where(row => row.ItemId == itemId)
            .OrderByDescending(row => row.CreatedUtc).ThenByDescending(row => row.Id).Take(20).ToListAsync(cancellationToken);
        return rows.Select(row => SuggestionViews.Summary(row, version)).ToArray();
    }

    public async Task<ClothingDetail> ReviewAsync(Guid itemId, Guid suggestionId, ClothingPatch patch,
        bool discard, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        // Lock and check the owner-scoped aggregate before reading/applying a proposal.
        var locked = await database.ClothingItems.Where(row => row.Id == itemId && row.Version == patch.ExpectedVersion)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Version, row => row.Version), cancellationToken);
        if (locked != 1)
        {
            var current = await database.ClothingItems.AsNoTracking().Where(row => row.Id == itemId)
                .Select(row => (long?)row.Version).SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();
            throw new ConcurrencyConflictException(current);
        }
        var item = await database.ClothingItems.SingleAsync(row => row.Id == itemId, cancellationToken);
        var suggestion = await database.ClothingSuggestions.SingleOrDefaultAsync(row => row.Id == suggestionId && row.ItemId == itemId, cancellationToken)
            ?? throw NotFound();
        if (suggestion.ReviewStatus != SuggestionReviewStatus.Pending)
            throw new WardrobeRequestException(409, "suggestion_already_reviewed", "This suggestion has already been reviewed.");
        if (!discard)
        {
            if (suggestion.BaseItemVersion != item.Version)
                throw new WardrobeRequestException(409, "suggestion_stale", "Newer owner changes exist. Keep them, or copy selected suggestion fields into a manual edit.");
            var fields = ClothingSuggestionValidator.Parse(suggestion.SuggestedFieldsJson);
            ClothingMetadataEdits.Apply(item, SuggestedPatch(item, fields, patch.ExpectedVersion), true);
            // Explicit owner corrections always win over the provider proposal.
            ClothingMetadataEdits.Apply(item, patch, true);
            database.Entry(item).Property(row => row.UpdatedUtc).IsModified = true;
            suggestion.ReviewStatus = SuggestionReviewStatus.Approved;
        }
        else
        {
            suggestion.ReviewStatus = SuggestionReviewStatus.Discarded;
            if (item.ReviewState == ReviewState.NeedsReview &&
                !await database.ClothingSuggestions.AnyAsync(row => row.ItemId == itemId &&
                    row.Id != suggestionId && row.ReviewStatus == SuggestionReviewStatus.Pending &&
                    row.BaseItemVersion == item.Version, cancellationToken))
                item.ReviewState = ReviewState.Draft;
        }
        suggestion.ReviewedUtc = timeProvider.GetUtcNow().UtcDateTime;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await catalog.GetAsync(itemId, cancellationToken);
    }

    private static ClothingPatch SuggestedPatch(ClothingItem item, ClothingSuggestionFields fields, long version)
    {
        bool Certain(string name) => !fields.UncertainFields.Contains(name, StringComparer.Ordinal);
        return new ClothingPatch
        {
            ExpectedVersion = version,
            Name = new(Certain("name"), fields.Name),
            Category = new(Certain("category") && fields.Category != ClothingCategory.Other, fields.Category),
            Subcategory = new(Certain("subcategory") && fields.Subcategory is not null, fields.Subcategory),
            Brand = new(Certain("brand") && fields.Brand is not null, fields.Brand),
            SizeLabel = new(Certain("sizeLabel") && fields.SizeLabel is not null, fields.SizeLabel),
            Material = new(Certain("material") && fields.Material is not null, fields.Material),
            PrimaryColour = new(Certain("primaryColour") && fields.PrimaryColour != Colour.Unknown, fields.PrimaryColour),
            SecondaryColour = new(Certain("secondaryColour") && fields.SecondaryColour is not null and not Colour.Unknown, fields.SecondaryColour),
            Formality = new(Certain("formality") && fields.Formality != Formality.Unknown, fields.Formality),
            Seasons = new(Certain("seasons") && !fields.Seasons.Contains(Season.Unknown), fields.Seasons.ToList()),
            Warmth = new(Certain("warmth") && fields.Warmth != Warmth.Unknown, fields.Warmth),
            Notes = new(Certain("notes") && item.Notes is null && fields.Notes is not null, fields.Notes)
        };
    }

    private static WardrobeRequestException NotFound() => new(404, "not_found", "The requested resource was not found.");
}

internal static class SuggestionViews
{
    public static ClothingSuggestionSummary Summary(ClothingSuggestion row, long currentVersion) =>
        new(row.Id, row.Source, row.ProviderName, row.ModelId, row.SchemaVersion,
            ClothingSuggestionValidator.Parse(row.SuggestedFieldsJson), row.ReviewStatus, row.BaseItemVersion,
            row.ReviewStatus == SuggestionReviewStatus.Pending && row.BaseItemVersion != currentVersion,
            row.Source == "Fake", row.CreatedUtc, row.ReviewedUtc);
}
