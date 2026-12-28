using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Styling;

public static class OutfitProposalValidator
{
    private static readonly JsonSerializerOptions Serializer = CreateOptions();

    public static string Serialize(ProviderBatch batch) => JsonSerializer.Serialize(batch, Serializer);

    public static JsonElement Schema()
    {
        using var stream = typeof(OutfitProposalValidator).Assembly
            .GetManifestResourceStream("Wardrobe.Application.Styling.outfit-proposal.schema.json")
            ?? throw new InvalidOperationException("Outfit proposal schema is unavailable.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.Clone();
    }

    public static IReadOnlyList<ProviderOutfit> Validate(string json, StylistProviderRequest request)
    {
        if (Encoding.UTF8.GetByteCount(json) > 32768) throw Invalid("proposal_too_large");
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 10 });
            var root = Object(document.RootElement, "schemaVersion", "suggestions", "warnings");
            if (!root["schemaVersion"].TryGetInt32(out var version) || version != 1)
                throw Invalid("proposal_schema_invalid");
            foreach (var warning in Array(root["warnings"], 5)) ReadText(warning, 200);
            var candidates = request.Candidates.ToDictionary(item => item.Id, item => item.Category);
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var results = new List<ProviderOutfit>();
            foreach (var raw in Array(root["suggestions"], request.Count))
            {
                var entry = Object(raw, "title", "explanation", "items");
                var items = Array(entry["items"], OutfitRules.MaxItems).Select(ParseItem).ToArray();
                var selections = items.Select(item => new OutfitSelection(item.ClothingItemId, item.Slot)).ToArray();
                if (OutfitRules.Validate(selections, candidates) is not null)
                    throw Invalid("proposal_invalid_selection");
                if (request.LockedItems.Any(item => !items.Contains(item)))
                    throw Invalid("proposal_missing_lock");
                if (!keys.Add(OutfitRules.CombinationKey(selections)))
                    throw Invalid("proposal_duplicate_combination");
                results.Add(new ProviderOutfit(ReadText(entry["title"], 160),
                    ReadText(entry["explanation"], 600), items));
            }
            if (results.Count == 0) throw Invalid("proposal_empty");
            return results;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException)
        {
            throw Invalid("proposal_schema_invalid");
        }
    }

    private static ProviderSelection ParseItem(JsonElement raw)
    {
        var item = Object(raw, "clothingItemId", "slot");
        if (!item["clothingItemId"].TryGetGuid(out var id) || id == Guid.Empty)
            throw Invalid("proposal_invalid_id");
        var slot = item["slot"].GetString();
        if (slot is null || !Enum.GetNames<OutfitSlot>().Contains(slot, StringComparer.Ordinal))
            throw Invalid("proposal_invalid_slot");
        return new ProviderSelection(id, Enum.Parse<OutfitSlot>(slot));
    }

    private static Dictionary<string, JsonElement> Object(JsonElement value, params string[] fields)
    {
        if (value.ValueKind != JsonValueKind.Object) throw Invalid("proposal_schema_invalid");
        var found = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
            if (!fields.Contains(property.Name, StringComparer.Ordinal) || !found.TryAdd(property.Name, property.Value))
                throw Invalid("proposal_schema_invalid");
        if (found.Count != fields.Length) throw Invalid("proposal_schema_invalid");
        return found;
    }

    private static JsonElement.ArrayEnumerator Array(JsonElement value, int max)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() > max)
            throw Invalid("proposal_schema_invalid");
        return value.EnumerateArray();
    }

    private static string ReadText(JsonElement value, int max)
    {
        var text = value.GetString()?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > max || text.Any(char.IsControl))
            throw Invalid("proposal_schema_invalid");
        return text;
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }

    private static StylistProviderException Invalid(string code) => new(code, canRepair: true);
}
