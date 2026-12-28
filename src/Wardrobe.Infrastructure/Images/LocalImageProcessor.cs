using System.Runtime.InteropServices;
using SkiaSharp;
using Wardrobe.Application.Images;
using Wardrobe.Application.Wardrobe;

namespace Wardrobe.Infrastructure.Images;

/// <summary>Bounded, local pixel-only PNG encoding. Native calls are cooperatively, not forcibly, cancellable.</summary>
public sealed class LocalImageProcessor(PrivateAssetStore assets, WardrobeMediaOptions options, LocalMaskProcess segmentation)
    : IImageProcessor, IDisposable
{
    private readonly SemaphoreSlim decoderGate = new(1, 1);

    public Task<PreparedImage> SanitiseOriginalAsync(string rawStagingPath, CancellationToken cancellationToken) =>
        ProcessAsync(rawStagingPath, null, cancellationToken);

    public Task<PreparedImage> CreateThumbnailAsync(string originalStorageKey, CancellationToken cancellationToken) =>
        CopyAndProcessAsync(originalStorageKey, options.ThumbnailLongEdge, cancellationToken);

    public Task<PreparedImage> CreateRecognitionImageAsync(string originalStorageKey, CancellationToken cancellationToken) =>
        CopyAndProcessAsync(originalStorageKey, 1024, cancellationToken);

    public async Task<PreparedImage> CreateBackgroundRemovedImageAsync(string originalStorageKey, CancellationToken cancellationToken)
    {
        var frame = await WithDecoderAsync(async () =>
        {
            await using var original = assets.OpenObject(originalStorageKey);
            using var colourSpace = SKColorSpace.CreateSrgb();
            using var pixels = await ReadUprightAsync(original, colourSpace, cancellationToken);
            return CreateModelFrame(pixels, colourSpace, cancellationToken);
        }, cancellationToken);

        // Inference must not hold the native decoder gate or retain the full-size working bitmap.
        var mask = await segmentation.PredictAsync(frame.Rgb, cancellationToken);
        ValidateMask(mask, frame.Alpha);

        return await WithDecoderAsync(async () =>
        {
            await using var original = assets.OpenObject(originalStorageKey);
            using var colourSpace = SKColorSpace.CreateSrgb();
            using var pixels = await ReadUprightAsync(original, colourSpace, cancellationToken);
            ApplyMask(pixels, mask);
            return await EncodeAsync(pixels, cancellationToken);
        }, cancellationToken);
    }

    private async Task<PreparedImage> CopyAndProcessAsync(string originalStorageKey, int longEdge, CancellationToken cancellationToken)
    {
        // Only internal opaque keys reach the decoder. No image URL or raw client path is accepted.
        await using var source = assets.OpenObject(originalStorageKey);
        var copy = assets.NewStage();
        try
        {
            await using (var destination = assets.CreateStage(copy))
                await source.CopyToAsync(destination, cancellationToken);
            return await ProcessAsync(copy, longEdge, cancellationToken);
        }
        finally { assets.DeleteStage(copy); }
    }

    private Task<PreparedImage> ProcessAsync(string inputPath, int? longEdge, CancellationToken cancellationToken) =>
        WithDecoderAsync(async () =>
        {
            await using var source = assets.OpenStage(inputPath);
            using var colourSpace = SKColorSpace.CreateSrgb();
            using var upright = await ReadUprightAsync(source, colourSpace, cancellationToken);
            using var resized = longEdge is int edge ? Resize(upright, colourSpace, edge) : null;
            return await EncodeAsync(resized ?? upright, cancellationToken);
        }, cancellationToken);

    private async Task<T> WithDecoderAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        await decoderGate.WaitAsync(cancellationToken);
        try { return await operation(); }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new WardrobeRequestException(503, "image_processor_unavailable", "Install the supported local image-processing runtime before uploading.");
        }
        finally { decoderGate.Release(); }
    }

    private async Task<SKBitmap> ReadUprightAsync(Stream source, SKColorSpace colourSpace, CancellationToken cancellationToken)
    {
        var signature = new byte[26];
        var read = await source.ReadAtLeastAsync(signature, 26, throwOnEndOfStream: false, cancellationToken);
        var format = Format(signature, read);
        if (format == SKEncodedImageFormat.Png && read > 24 && signature[24] == 16)
            throw new WardrobeRequestException(415, "unsupported_image_depth", "Use an 8-bit PNG, JPEG, or WebP. High-bit-depth PNG processing is not supported.");
        source.Position = 0;
        using var codec = SKCodec.Create(source);
        if (codec is null || codec.EncodedFormat != format) throw InvalidImage();
        var width = codec.Info.Width;
        var height = codec.Info.Height;
        if (width <= 0 || height <= 0 || width > 16384 || height > 16384 || (long)width * height > options.MaxImagePixels)
            throw new WardrobeRequestException(413, "image_dimensions_exceeded", "Choose an image within the decoded megapixel limit.");
        if (codec.FrameCount > 1)
            throw new WardrobeRequestException(415, "animated_image_unsupported", "Use a still JPEG, PNG, or WebP image.");

        using var pixels = Allocate(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul, colourSpace));
        cancellationToken.ThrowIfCancellationRequested();
        if (codec.GetPixels(pixels.Info, pixels.GetPixels()) != SKCodecResult.Success) throw InvalidImage();
        cancellationToken.ThrowIfCancellationRequested();
        return Orient(pixels, codec.EncodedOrigin, colourSpace);
    }

    private async Task<PreparedImage> EncodeAsync(SKBitmap pixels, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Encoding from pixels does not copy EXIF, GPS, IPTC, XMP, or arbitrary source chunks.
        using var image = SKImage.FromBitmap(pixels);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        if (encoded is null || encoded.Size > options.MaxImagePixels * 5 + 1024 * 1024)
            throw InvalidImage();
        cancellationToken.ThrowIfCancellationRequested();
        var path = assets.NewStage();
        try
        {
            await using (var output = assets.CreateStage(path))
            {
                using var bytes = encoded.AsStream();
                await bytes.CopyToAsync(output, cancellationToken);
                await output.FlushAsync(cancellationToken);
            }
            return await assets.PublishPngAsync(path, pixels.Width, pixels.Height, cancellationToken);
        }
        finally { assets.DeleteStage(path); }
    }

    private static ModelFrame CreateModelFrame(SKBitmap image, SKColorSpace colourSpace, CancellationToken cancellationToken)
    {
        const int edge = LocalMaskProcess.Edge;
        using var preview = image.Resize(new SKImageInfo(edge, edge, SKColorType.Rgba8888, SKAlphaType.Premul, colourSpace),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None)) ?? throw InvalidImage();
        var rgb = new byte[edge * edge * 3];
        var alpha = new byte[edge * edge];
        for (var y = 0; y < edge; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var x = 0; x < edge; x++)
            {
                var pixel = preview.GetPixel(x, y);
                var index = y * edge + x;
                alpha[index] = pixel.Alpha;
                rgb[index * 3] = OverWhite(pixel.Red, pixel.Alpha);
                rgb[index * 3 + 1] = OverWhite(pixel.Green, pixel.Alpha);
                rgb[index * 3 + 2] = OverWhite(pixel.Blue, pixel.Alpha);
            }
        }
        return new ModelFrame(rgb, alpha);
    }

    private static byte OverWhite(byte channel, byte alpha) =>
        (byte)((channel * alpha + 255 * (255 - alpha) + 127) / 255);

    private static void ValidateMask(byte[] mask, byte[] originalAlpha)
    {
        if (mask.Length != originalAlpha.Length) throw LocalMaskProcess.InvalidMask();
        var kept = 0;
        var removed = 0;
        for (var index = 0; index < mask.Length; index++)
        {
            if (originalAlpha[index] < 240) continue;
            if (mask[index] >= 240) kept++;
            if (mask[index] == 0) removed++;
        }
        if (Math.Min(kept, removed) < mask.Length / 100)
            throw new WardrobeRequestException(422, "background_mask_inconclusive",
                "No clear foreground could be separated. Keep the original or try another photo.");
    }

    private static void ApplyMask(SKBitmap original, byte[] mask)
    {
        const int edge = LocalMaskProcess.Edge;
        using var alpha = Allocate(new SKImageInfo(edge, edge, SKColorType.Alpha8, SKAlphaType.Premul));
        var pixels = alpha.GetPixels();
        for (var row = 0; row < edge; row++)
            Marshal.Copy(mask, row * edge, IntPtr.Add(pixels, row * alpha.RowBytes), edge);
        alpha.NotifyPixelsChanged();
        using var matte = SKImage.FromBitmap(alpha);
        using var paint = new SKPaint { BlendMode = SKBlendMode.DstIn };
        using var canvas = new SKCanvas(original);
        canvas.DrawImage(matte, new SKRect(0, 0, original.Width, original.Height),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None), paint);
        canvas.Flush();
    }

    private static SKBitmap Allocate(SKImageInfo info)
    {
        var bitmap = new SKBitmap();
        if (bitmap.TryAllocPixels(info)) return bitmap;
        bitmap.Dispose();
        throw new WardrobeRequestException(503, "image_memory_unavailable", "Image processing is temporarily unavailable.");
    }

    private static SKEncodedImageFormat Format(byte[] bytes, int length)
    {
        if (length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff) return SKEncodedImageFormat.Jpeg;
        if (length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return SKEncodedImageFormat.Png;
        if (length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8))
            return SKEncodedImageFormat.Webp;
        throw new WardrobeRequestException(415, "unsupported_image",
            "Use JPEG, PNG, or WebP. For HEIC/HEIF, choose a compatible camera format or convert the photo to JPEG.");
    }

    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin, SKColorSpace colourSpace)
    {
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var result = Allocate(new SKImageInfo(swap ? source.Height : source.Width,
            swap ? source.Width : source.Height, SKColorType.Rgba8888, SKAlphaType.Premul, colourSpace));
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        var w = source.Width;
        var h = source.Height;
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity
        };
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(source, 0, 0);
        canvas.Flush();
        return result;
    }

    private static SKBitmap Resize(SKBitmap image, SKColorSpace colourSpace, int longEdge)
    {
        var scale = Math.Min(1.0, longEdge / (double)Math.Max(image.Width, image.Height));
        var width = Math.Max(1, (int)Math.Round(image.Width * scale));
        var height = Math.Max(1, (int)Math.Round(image.Height * scale));
        return image.Resize(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul, colourSpace),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None)) ?? throw InvalidImage();
    }

    private static WardrobeRequestException InvalidImage() =>
        new(400, "invalid_image", "The image could not be decoded completely. Choose another supported photo.");

    private sealed record ModelFrame(byte[] Rgb, byte[] Alpha);

    public void Dispose() => decoderGate.Dispose();
}
