using SkiaSharp;

namespace Snail.Imagery.Server.Silhouettes;

/// <summary>A thing found in a picture.</summary>
/// <param name="Number">The number of its box, or 1 for the subject.</param>
/// <param name="Mask">A grey bitmap as large as the picture, white where the thing is; whoever takes it disposes it.</param>
/// <param name="Coverage">The share of its box it fills, or of the picture.</param>
/// <param name="Sureness">How sure the model is; null when it does not say.</param>
internal sealed record FoundThing(int Number, SKBitmap Mask, double Coverage, double? Sureness);

/// <summary>What the networks share: the picture as they take it, and masks as large as the picture.</summary>
internal static class Masks
{
    /// <summary>From this value on a pixel counts as the thing's.</summary>
    private const byte Half = 128;

    private static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    /// <summary>A part of the picture at another size, what is outside the picture or transparent black.</summary>
    public static SKBitmap PartOf(SKBitmap picture, SKRect part, int width, int height)
    {
        SKBitmap shown = new(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using SKCanvas canvas = new(shown);
        using SKImage image = SKImage.FromBitmap(picture);

        canvas.Clear(SKColors.Black);
        canvas.DrawImage(image, part, SKRect.Create(width, height), Smooth);

        return shown;
    }

    /// <summary>A black mask.</summary>
    public static SKBitmap Empty(int width, int height)
    {
        SKBitmap mask = new(width, height, SKColorType.Gray8, SKAlphaType.Opaque);
        mask.Erase(SKColors.Black);

        return mask;
    }

    /// <summary>A mask as large as <paramref name="picture"/>: <paramref name="found"/> laid over <paramref name="place"/> within <paramref name="limits"/>, black around it and where the picture is transparent.</summary>
    public static SKBitmap Laid(SKBitmap found, SKBitmap picture, SKRect place, SKRect limits)
    {
        SKBitmap mask = Empty(picture.Width, picture.Height);

        using (SKCanvas canvas = new(mask))
        using (SKImage image = SKImage.FromBitmap(found))
        {
            canvas.ClipRect(limits);
            canvas.DrawImage(image, place, new SKSamplingOptions(SKCubicResampler.Mitchell));
        }

        if (picture.AlphaType != SKAlphaType.Opaque)
            Dim(mask, picture);

        return mask;
    }

    /// <summary>The share of <paramref name="box"/> that <paramref name="mask"/> covers.</summary>
    public static double CoverageOf(SKBitmap mask, SKRectI box)
    {
        box.Intersect(new SKRectI(0, 0, mask.Width, mask.Height));
        ReadOnlySpan<byte> pixels = mask.GetPixelSpan();
        long covered = 0;

        for (int y = box.Top; y < box.Bottom; y++)
        {
            foreach (byte pixel in pixels.Slice((y * mask.RowBytes) + box.Left, box.Width))
                covered += pixel >= Half ? 1 : 0;
        }

        return (double)covered / Math.Max(1L, (long)box.Width * box.Height);
    }

    private static void Dim(SKBitmap mask, SKBitmap picture)
    {
        Span<byte> pixels = mask.GetPixelSpan();
        ReadOnlySpan<byte> colours = picture.GetPixelSpan();

        for (int y = 0; y < mask.Height; y++)
        {
            for (int x = 0; x < mask.Width; x++)
            {
                ref byte pixel = ref pixels[(y * mask.RowBytes) + x];
                pixel = (byte)(pixel * colours[(y * picture.RowBytes) + (x * 4) + 3] / byte.MaxValue);
            }
        }
    }
}
