namespace Wardrobe.Core.Entities;

public enum ClothingCategory { Top, Bottom, Outerwear, Footwear, Accessory, OnePiece, Other }
public enum Colour { Black, White, Grey, Navy, Blue, Green, Brown, Beige, Cream, Red, Orange, Yellow, Purple, Pink, Multicolour, Other, Unknown }
public enum Formality { Casual, SmartCasual, Business, Formal, Sportswear, Unknown }
public enum Season { Spring, Summer, Autumn, Winter, AllSeason, Unknown }
public enum Warmth { Light, Medium, Heavy, Unknown }
public enum Availability { Available, Laundry, Unavailable }
public enum ReviewState { Draft, NeedsReview, Ready }
public enum ImageKind { Original, Thumbnail, Processed }
public enum ProcessingOperation { Thumbnail, BackgroundRemoval, Tagging }
public enum ProcessingStatus { Pending, Running, Succeeded, Failed, Cancelled }
public enum OutfitSlot { BaseTop, Bottom, OnePiece, MidLayer, Outerwear, Footwear, Accessory }
public enum OutfitSource { Manual, AI }
public enum PackingSource { Generated, Manual }
public enum SuggestionReviewStatus { Pending, Approved, Discarded }
