using System.ComponentModel.DataAnnotations;
using Wardrobe.Application.Wardrobe;
using Wardrobe.Core.Entities;

namespace Wardrobe.Api.Contracts;

public sealed class EditClothingRequest
{
    internal HashSet<string> SuppliedFields { get; } = [];
    [Range(1, long.MaxValue)]
    public long ExpectedVersion { get; init; }
    private string? name;
    public string? Name
    {
        get => name;
        init { name = value; SuppliedFields.Add(nameof(Name)); }
    }
    private ClothingCategory? category;
    public ClothingCategory? Category
    {
        get => category;
        init { category = value; SuppliedFields.Add(nameof(Category)); }
    }
    private string? subcategory;
    public string? Subcategory
    {
        get => subcategory;
        init { subcategory = value; SuppliedFields.Add(nameof(Subcategory)); }
    }
    private string? brand;
    public string? Brand
    {
        get => brand;
        init { brand = value; SuppliedFields.Add(nameof(Brand)); }
    }
    private string? sizeLabel;
    public string? SizeLabel
    {
        get => sizeLabel;
        init { sizeLabel = value; SuppliedFields.Add(nameof(SizeLabel)); }
    }
    private string? material;
    public string? Material
    {
        get => material;
        init { material = value; SuppliedFields.Add(nameof(Material)); }
    }
    private Colour? primaryColour;
    public Colour? PrimaryColour
    {
        get => primaryColour;
        init { primaryColour = value; SuppliedFields.Add(nameof(PrimaryColour)); }
    }
    private Colour? secondaryColour;
    public Colour? SecondaryColour
    {
        get => secondaryColour;
        init { secondaryColour = value; SuppliedFields.Add(nameof(SecondaryColour)); }
    }
    private Formality? formality;
    public Formality? Formality
    {
        get => formality;
        init { formality = value; SuppliedFields.Add(nameof(Formality)); }
    }
    private List<Season>? seasons;
    public List<Season>? Seasons
    {
        get => seasons;
        init { seasons = value; SuppliedFields.Add(nameof(Seasons)); }
    }
    private Warmth? warmth;
    public Warmth? Warmth
    {
        get => warmth;
        init { warmth = value; SuppliedFields.Add(nameof(Warmth)); }
    }
    private Availability? availability;
    public Availability? Availability
    {
        get => availability;
        init { availability = value; SuppliedFields.Add(nameof(Availability)); }
    }
    private string? notes;
    public string? Notes
    {
        get => notes;
        init { notes = value; SuppliedFields.Add(nameof(Notes)); }
    }
    private long? purchasePriceMinor;
    public long? PurchasePriceMinor
    {
        get => purchasePriceMinor;
        init { purchasePriceMinor = value; SuppliedFields.Add(nameof(PurchasePriceMinor)); }
    }
    private string? currencyCode;
    public string? CurrencyCode
    {
        get => currencyCode;
        init { currencyCode = value; SuppliedFields.Add(nameof(CurrencyCode)); }
    }

    public ClothingPatch ToPatch() => new()
    {
        ExpectedVersion = ExpectedVersion,
        Name = new(SuppliedFields.Contains(nameof(Name)), Name),
        Category = new(SuppliedFields.Contains(nameof(Category)), Category),
        Subcategory = new(SuppliedFields.Contains(nameof(Subcategory)), Subcategory),
        Brand = new(SuppliedFields.Contains(nameof(Brand)), Brand),
        SizeLabel = new(SuppliedFields.Contains(nameof(SizeLabel)), SizeLabel),
        Material = new(SuppliedFields.Contains(nameof(Material)), Material),
        PrimaryColour = new(SuppliedFields.Contains(nameof(PrimaryColour)), PrimaryColour),
        SecondaryColour = new(SuppliedFields.Contains(nameof(SecondaryColour)), SecondaryColour),
        Formality = new(SuppliedFields.Contains(nameof(Formality)), Formality),
        Seasons = new(SuppliedFields.Contains(nameof(Seasons)), Seasons),
        Warmth = new(SuppliedFields.Contains(nameof(Warmth)), Warmth),
        Availability = new(SuppliedFields.Contains(nameof(Availability)), Availability),
        Notes = new(SuppliedFields.Contains(nameof(Notes)), Notes),
        PurchasePriceMinor = new(SuppliedFields.Contains(nameof(PurchasePriceMinor)), PurchasePriceMinor),
        CurrencyCode = new(SuppliedFields.Contains(nameof(CurrencyCode)), CurrencyCode),
    };
}
