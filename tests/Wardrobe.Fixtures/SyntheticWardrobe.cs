using System.Runtime.InteropServices;
using SkiaSharp;
using Wardrobe.Application.Images;
using Wardrobe.Core.Entities;
using Wardrobe.Infrastructure.Images;
using Wardrobe.Infrastructure.Persistence;
using Wardrobe.Infrastructure.Storage;

namespace Wardrobe.Fixtures;

public static class SyntheticWardrobe
{
    private static readonly ClothingCategory[] Categories =
    [
        ClothingCategory.Top, ClothingCategory.Bottom, ClothingCategory.Footwear,
        ClothingCategory.Outerwear, ClothingCategory.Accessory, ClothingCategory.OnePiece
    ];

    internal static async Task<IReadOnlyList<ClothingItem>> SeedAsync(WardrobeDbContext database,
        PrivateDataDirectory storage, Guid ownerId, int count, CancellationToken token)
    {
        if (count is < 0 or > 300) throw new ArgumentOutOfRangeException(nameof(count));
        var assets = new PrivateAssetStore(storage, new WardrobeMediaOptions(15 * 1024 * 1024, 25_000_000, 2));
        var garments = new List<ClothingItem>(count);
        for (var index = 0; index < count; index++)
        {
            token.ThrowIfCancellationRequested();
            var category = Categories[index % Categories.Length];
            var garment = new ClothingItem
            {
                OwnerId = ownerId, Name = $"Fixture {category} {index + 1:000}", Category = category,
                ReviewState = ReviewState.Ready, PrimaryColour = index % 2 == 0 ? Colour.Blue : Colour.Brown,
                Availability = index >= 6 && index % 7 == 0 ? Availability.Unavailable : Availability.Available,
                Formality = index % 3 == 0 ? Formality.SmartCasual : Formality.Casual,
                Seasons = index % 2 == 0 ? [Season.AllSeason] : [Season.Spring, Season.Autumn],
                Warmth = index % 3 == 0 ? Warmth.Heavy : Warmth.Medium,
                PurchasePriceMinor = 1200 + index * 100, CurrencyCode = "GBP"
            };
            database.ClothingItems.Add(garment);
            garments.Add(garment);
            var image = Png(index % 2 != 0);
            foreach (var kind in new[] { ImageKind.Original, ImageKind.Thumbnail })
            {
                var stage = assets.NewStage();
                try
                {
                    await using (var output = assets.CreateStage(stage))
                        await output.WriteAsync(image, token);
                    var saved = await assets.PublishPngAsync(stage, 96, 64, token);
                    database.ClothingImages.Add(new ClothingImage
                    {
                        OwnerId = ownerId, ItemId = garment.Id, Kind = kind, MimeType = "image/png",
                        StorageKey = saved.StorageKey, Width = saved.Width, Height = saved.Height,
                        Sha256 = saved.Sha256, ByteCount = saved.ByteCount, IsPrimary = kind == ImageKind.Original
                    });
                }
                finally { assets.DeleteStage(stage); }
            }
        }
        await database.SaveChangesAsync(token);
        return garments;
    }

    public static byte[] Png(bool secondColour = false) => EncodeGarment(SKEncodedImageFormat.Png, secondColour);
    public static byte[] SegmentationPng() => EncodeGarment(SKEncodedImageFormat.Png, false, scale: 8);
    public static byte[] WebP() => EncodeGarment(SKEncodedImageFormat.Webp, false);

    public static byte[] OversizePng()
    {
        using var bitmap = new SKBitmap(16_385, 1);
        bitmap.Erase(SKColors.White);
        using var image = SKImage.FromBitmap(bitmap);
        using var bytes = image.Encode(SKEncodedImageFormat.Png, 90);
        return bytes.ToArray();
    }

    public static byte[] RotatedJpeg()
    {
        var jpeg = EncodeGarment(SKEncodedImageFormat.Jpeg, false);
        // A standard Exif segment with a big-endian TIFF orientation of 6.
        byte[] exif =
        [
            0xff, 0xe1, 0x00, 0x22, 0x45, 0x78, 0x69, 0x66, 0, 0,
            0x4d, 0x4d, 0, 0x2a, 0, 0, 0, 8, 0, 1,
            0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0, 0, 0, 0, 0
        ];
        return [.. jpeg.AsSpan(0, 2), .. exif, .. jpeg.AsSpan(2)];
    }

    public static byte[] BenchmarkJpeg(CancellationToken token)
    {
        const int edge = 2800;
        const int targetBytes = 5 * 1024 * 1024;
        using var pixels = new SKBitmap(edge, edge, SKColorType.Bgra8888, SKAlphaType.Opaque);
        var random = new Random(30417);
        var row = new int[edge];
        for (var y = 0; y < edge; y++)
        {
            token.ThrowIfCancellationRequested();
            for (var x = 0; x < edge; x++)
            {
                var noise = random.Next(256);
                var red = (noise + x / 16) & 255;
                var green = (noise + y / 16) & 255;
                var blue = (noise + (x + y) / 32) & 255;
                row[x] = unchecked((int)0xff000000) | (red << 16) | (green << 8) | blue;
            }
            Marshal.Copy(row, 0, IntPtr.Add(pixels.GetPixels(), y * pixels.RowBytes), edge);
        }
        pixels.NotifyPixelsChanged();

        using var image = SKImage.FromBitmap(pixels);
        byte[]? closest = null;
        var lower = 45;
        var upper = 100;
        while (lower <= upper)
        {
            token.ThrowIfCancellationRequested();
            var quality = (lower + upper) / 2;
            using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, quality);
            var bytes = encoded.ToArray();
            if (closest is null || Math.Abs(bytes.Length - targetBytes) < Math.Abs(closest.Length - targetBytes))
                closest = bytes;
            if (bytes.Length < targetBytes) lower = quality + 1;
            else upper = quality - 1;
        }
        if (closest is null || Math.Abs(closest.Length - targetBytes) > 512 * 1024)
            throw new InvalidOperationException("The local JPEG encoder did not produce the expected workload size.");
        return closest;
    }

    private static byte[] EncodeGarment(SKEncodedImageFormat format, bool secondColour, int scale = 1)
    {
        using var bitmap = new SKBitmap(96 * scale, 64 * scale);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(239, 232, 218));
        canvas.Scale(scale);
        using var paint = new SKPaint { Color = secondColour ? new SKColor(120, 59, 45) : new SKColor(28, 71, 117), IsAntialias = true };
        using var garment = new SKPath();
        garment.MoveTo(37, 13);
        garment.LineTo(24, 18);
        garment.LineTo(16, 32);
        garment.LineTo(27, 38);
        garment.LineTo(35, 30);
        garment.LineTo(35, 54);
        garment.LineTo(62, 54);
        garment.LineTo(62, 30);
        garment.LineTo(69, 38);
        garment.LineTo(80, 32);
        garment.LineTo(72, 18);
        garment.LineTo(59, 13);
        garment.QuadTo(48, 26, 37, 13);
        garment.Close();
        canvas.DrawPath(garment, paint);
        canvas.Flush();
        using var image = SKImage.FromBitmap(bitmap);
        using var bytes = image.Encode(format, 90);
        return bytes.ToArray();
    }
}
