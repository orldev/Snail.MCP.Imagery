using SkiaSharp;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>Cuts a thing out and takes the colour of its old background out of the edges.</summary>
/// <remarks>
/// A pixel of an edge is the thing and the background mixed, and cut out as it is it carries a rim of the old background
/// onto the new one. The colour of the thing alone is estimated from the colours around, the way the authors of BiRefNet
/// do it: "Approximate Fast Foreground Colour Estimation" (Forte, 2021), a coarse pass and then a fine one.
/// </remarks>
internal static class CleanCutout
{
    /// <summary>How far around a pixel the coarse pass looks, in pixels.</summary>
    private const int Coarse = 45;

    /// <summary>How far the fine pass looks.</summary>
    private const int Fine = 3;

    /// <summary>The place of the transparency among the four bytes of a pixel.</summary>
    private const int Transparency = 3;

    /// <summary>The thing <paramref name="mask"/> shows in <paramref name="picture"/>, on transparency.</summary>
    /// <remarks>
    /// Only the part around the thing is worked on: a window takes a tenth of the picture of its car. The channels go one
    /// after another, each spread over the cores by its planes: on a cutout of 1536×1024 side by side they took 60 MB the
    /// first time and 31 ms, a channel's four planes each, and one after another spread so 28 MB and 16 ms.
    /// </remarks>
    public static SKBitmap Of(SKBitmap picture, SKBitmap mask)
    {
        SKBitmap cutout = new(picture.Info.WithAlphaType(SKAlphaType.Unpremul));
        cutout.Erase(SKColors.Transparent);
        SKRectI part = PartOf(mask);

        if (part.IsEmpty)
            return cutout;

        using Plane share = Plane.Of(mask, part, 0);
        using Plane coarse = share.Blurred(Coarse);
        using Plane fine = share.Blurred(Fine);

        for (int channel = 0; channel < Transparency; channel++)
            Clean(picture, cutout, part, channel, share, coarse, fine);

        share.Write(cutout, part, Transparency, share);

        return cutout;
    }

    /// <summary>Writes one channel of the thing, its edges cleaned, into <paramref name="cutout"/>.</summary>
    private static void Clean(SKBitmap picture, SKBitmap cutout, SKRectI part, int channel, Plane share, Plane coarse, Plane fine)
    {
        using Plane colours = Plane.Of(picture, part, channel);
        using Plane thing = colours.Copied();
        using Plane background = colours.Copied();

        colours.Part(thing, background, share, coarse, Coarse);
        colours.Part(thing, background, share, fine, Fine);

        thing.Write(cutout, part, channel, share);
    }

    /// <summary>The part of the picture with the thing and what the passes see around it; empty when there is no thing.</summary>
    private static SKRectI PartOf(SKBitmap mask)
    {
        SKRectI part = new(mask.Width, mask.Height, 0, 0);

        for (int y = 0; y < mask.Height; y++)
        {
            ReadOnlySpan<byte> row = mask.GetPixelSpan().Slice(y * mask.RowBytes, mask.Width);
            int first = row.IndexOfAnyExcept((byte)0);

            if (first >= 0)
                part = new SKRectI(Math.Min(part.Left, first), Math.Min(part.Top, y), Math.Max(part.Right, row.LastIndexOfAnyExcept((byte)0) + 1), y + 1);
        }

        if (part.Right <= part.Left)
            return SKRectI.Empty;

        part.Inflate(Coarse, Coarse);
        part.Intersect(new SKRectI(0, 0, mask.Width, mask.Height));

        return part;
    }
}
