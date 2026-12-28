using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Wardrobe.Core.Entities;

namespace Wardrobe.Application.Recognition;

public static class ClothingSuggestionValidator
{
    public static IReadOnlyList<string> FieldNames { get; } = Array.AsReadOnly(new[]
    {
        "name", "category", "subcategory", "brand", "sizeLabel", "primaryColour",
        "secondaryColour", "material", "formality", "seasons", "warmth", "notes"
    });
    private static readonly HashSet<string> Required = [.. FieldNames, "schemaVersion", "uncertainFields"];
    private static readonly JsonSerializerOptions Serializer = CreateOptions();

    public static JsonElement Schema()
    {
        using var stream = typeof(ClothingSuggestionValidator).Assembly.GetManifestResourceStream(
            "Wardrobe.Application.Recognition.clothing-suggestion.schema.json")
            ?? throw new InvalidOperationException("The clothing suggestion schema is unavailable.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.Clone();
    }

    public static ClothingSuggestionFields Parse(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > 32768) throw Invalid();
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            if (document.RootElement.ValueKind != JsonValueKind.Object) throw Invalid();
            var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var property in document.RootElement.EnumerateObject())
                if (!Required.Contains(property.Name) || !values.TryAdd(property.Name, property.Value)) throw Invalid();
            if (values.Count != Required.Count || !values["schemaVersion"].TryGetInt32(out var version) || version != 1) throw Invalid();
            var seasons = Strings(values["seasons"], 6).Select(Controlled<Season>).Distinct().ToList();
            if (seasons.Count == 0) throw Invalid();
            seasons = seasons.Contains(Season.AllSeason) ? [Season.AllSeason] :
                seasons.Where(value => value != Season.Unknown || seasons.All(candidate => candidate == Season.Unknown)).Order().ToList();
            var uncertain = Strings(values["uncertainFields"], FieldNames.Count);
            if (uncertain.Distinct(StringComparer.Ordinal).Count() != uncertain.Count ||
                uncertain.Any(value => !FieldNames.Contains(value, StringComparer.Ordinal))) throw Invalid();
            return new ClothingSuggestionFields(1, Text(values["name"], 160, false)!, Controlled<ClothingCategory>(values["category"]),
                Text(values["subcategory"], 100, true), Text(values["brand"], 100, true), Text(values["sizeLabel"], 50, true),
                Controlled<Colour>(values["primaryColour"]),
                values["secondaryColour"].ValueKind == JsonValueKind.Null ? null : Controlled<Colour>(values["secondaryColour"]),
                Text(values["material"], 160, true), Controlled<Formality>(values["formality"]), seasons,
                Controlled<Warmth>(values["warmth"]), Text(values["notes"], 500, true), uncertain);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            throw Invalid();
        }
    }

    public static string Serialize(ClothingSuggestionFields fields) => JsonSerializer.Serialize(fields, Serializer);

    private static string? Text(JsonElement element, int max, bool nullable)
    {
        if (element.ValueKind == JsonValueKind.Null && nullable) return null;
        if (element.ValueKind != JsonValueKind.String) throw Invalid();
        var value = element.GetString()!.Trim();
        if (value.Length > max || value.Any(character => char.IsControl(character) && character is not '\n' and not '\r' and not '\t'))
            throw Invalid();
        if (value.Length == 0) return nullable ? null : throw Invalid();
        return value;
    }

    private static List<string> Strings(JsonElement element, int max)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() > max) throw Invalid();
        return element.EnumerateArray().Select(value => Text(value, 40, false)!).ToList();
    }

    private static T Controlled<T>(JsonElement element) where T : struct, Enum =>
        Controlled<T>(Text(element, 40, false)!);

    private static T Controlled<T>(string text) where T : struct, Enum
    {
        var key = text.Replace("-", "").Replace("_", "").Replace(" ", "");
        if (typeof(T) == typeof(Colour))
        {
            if (key.Equals("gray", StringComparison.OrdinalIgnoreCase)) key = "Grey";
            if (key.Equals("multicolor", StringComparison.OrdinalIgnoreCase)) key = "Multicolour";
        }
        var name = Enum.GetNames<T>().FirstOrDefault(value => value.Equals(key, StringComparison.OrdinalIgnoreCase));
        return name is not null ? Enum.Parse<T>(name) : throw Invalid();
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }

    private static VisionProviderException Invalid() =>
        new("vision_response_invalid", "The recognition response did not match the clothing schema. Review manually or retry.");
}
