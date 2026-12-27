using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Wardrobe.Infrastructure.Persistence;

internal static class EnumListConversion<T> where T : struct, Enum
{
    public static readonly ValueConverter<List<T>, string> Converter = new(
        values => Serialize(values), json => Deserialize(json));

    public static readonly ValueComparer<List<T>> Comparer = new(
        (left, right) => left != null && right != null && left.SequenceEqual(right),
        values => values.Aggregate(0, (hash, value) => HashCode.Combine(hash, value)),
        values => values.ToList());

    private static string Serialize(List<T> values) =>
        JsonSerializer.Serialize(values.Select(value => value.ToString()).ToArray());

    private static List<T> Deserialize(string json) =>
        (JsonSerializer.Deserialize<string[]>(json) ?? []).Select(value => Enum.Parse<T>(value)).ToList();
}

internal sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter() : base(value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc)) { }
}
