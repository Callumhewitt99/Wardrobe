using Wardrobe.Application.Contracts;
using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Styling;

public sealed record SaveOutfitRequest(string Name, string Occasion, IReadOnlyList<OutfitSelection> Items,
    Formality? DressCode = null, ManualWeather? Weather = null, string? Explanation = null,
    string? Notes = null, OutfitSource Source = OutfitSource.Manual);

public sealed class EditOutfitRequest
{
    private string? notes;
    public long ExpectedVersion { get; init; }
    public string? Name { get; init; }
    public string? Notes { get => notes; init { notes = value; IncludesNotes = true; } }
    internal bool IncludesNotes { get; private set; }
    public IReadOnlyList<OutfitSelection>? Items { get; init; }

    public OutfitEdit ToEdit() => new(ExpectedVersion, Name, IncludesNotes, Notes, Items);
}

public sealed record OutfitEdit(long ExpectedVersion, string? Name, bool IncludesNotes, string? Notes,
    IReadOnlyList<OutfitSelection>? Items);

public sealed record OutfitDetail(Guid Id, string Name, string Occasion, Formality? DressCode,
    ManualWeather? Weather, string Explanation, string? Notes, OutfitSource Source, long Version, DateTime CreatedUtc,
    DateTime UpdatedUtc, IReadOnlyList<StyledGarment> Items, IReadOnlyList<string> Warnings);

public sealed record RecordWearRequest(DateOnly WornDate, Guid? OutfitId = null, IReadOnlyList<Guid>? ItemIds = null,
    string? Notes = null);
public sealed record WearSummary(Guid Id, DateOnly WornDate, Guid? OutfitId, IReadOnlyList<Guid> ItemIds,
    string? Notes, DateTime CreatedUtc);

public interface IOutfitCatalog
{
    Task<PagedResponse<OutfitDetail>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<OutfitDetail> GetAsync(Guid id, CancellationToken cancellationToken);
    Task<OutfitDetail> SaveAsync(SaveOutfitRequest request, CancellationToken cancellationToken);
    Task<OutfitDetail> EditAsync(Guid id, OutfitEdit edit, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, long expectedVersion, CancellationToken cancellationToken);
}

public interface IWearHistory
{
    Task<WearSummary> RecordAsync(RecordWearRequest request, CancellationToken cancellationToken);
    Task<PagedResponse<WearSummary>> ListAsync(Guid? outfitId, Guid? clothingItemId, DateOnly? from,
        DateOnly? through, int page, int pageSize, CancellationToken cancellationToken);
}
