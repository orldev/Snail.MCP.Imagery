using SkiaSharp;
using Snail.Imagery.Server.Adapters.Onnx;

namespace Snail.Imagery.Server.Tests.Onnx;

/// <summary>The colour of the background does not stay on the edges of what was cut out.</summary>
public sealed class CleanCutoutTests
{
    private const int Edge = 100;

    /// <summary>A red thing on white whose edge is half of each: cut out plainly the edge would stay pink.</summary>
    [Fact]
    public void Of_AnEdgeMixedWithTheBackground_GivesItTheColourOfTheThing()
    {
        using SKBitmap picture = new(200, 200, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using SKBitmap mask = new(200, 200, SKColorType.Gray8, SKAlphaType.Opaque);

        for (int y = 0; y < 200; y++)
        {
            for (int x = 0; x < 200; x++)
            {
                picture.SetPixel(x, y, x < Edge ? new SKColor(200, 0, 0) : x == Edge ? new SKColor(228, 128, 128) : SKColors.White);
                mask.SetPixel(x, y, x < Edge ? SKColors.White : x == Edge ? new SKColor(128, 128, 128) : SKColors.Black);
            }
        }

        using SKBitmap cutout = CleanCutout.Of(picture, mask);
        SKColor mixed = cutout.GetPixel(Edge, 100);

        Assert.Equal(128, mixed.Alpha);
        Assert.InRange(mixed.Green, 0, 12);
        Assert.InRange(mixed.Red, 190, 210);
        Assert.Equal(new SKColor(200, 0, 0), cutout.GetPixel(50, 100));
        Assert.Equal(SKColors.Transparent.Alpha, cutout.GetPixel(150, 100).Alpha);
    }

    [Fact]
    public void Of_AnEmptyMask_IsTransparent()
    {
        using SKBitmap picture = new(20, 20, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using SKBitmap mask = new(20, 20, SKColorType.Gray8, SKAlphaType.Opaque);
        picture.Erase(SKColors.Olive);
        mask.Erase(SKColors.Black);

        using SKBitmap cutout = CleanCutout.Of(picture, mask);

        Assert.All(cutout.Pixels, pixel => Assert.Equal(0, pixel.Alpha));
    }

    /// <summary>The planes are rented from a pool, so a cutout after another of a different size must not carry anything of it.</summary>
    [Fact]
    public void Of_AfterAnotherPicture_GivesTheSameCutout()
    {
        using SKBitmap picture = Painted(120, 80, 7);
        using SKBitmap mask = Masked(120, 80, 7);
        using SKBitmap other = Painted(300, 260, 11);
        using SKBitmap otherMask = Masked(300, 260, 11);

        using SKBitmap first = CleanCutout.Of(picture, mask);
        using SKBitmap between = CleanCutout.Of(other, otherMask);
        using SKBitmap again = CleanCutout.Of(picture, mask);

        Assert.Equal(first.Bytes, again.Bytes);
    }

    private static SKBitmap Painted(int width, int height, int seed)
    {
        Random random = new(seed);
        SKBitmap picture = new(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
                picture.SetPixel(x, y, new SKColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)));
        }

        return picture;
    }

    private static SKBitmap Masked(int width, int height, int seed)
    {
        Random random = new(seed);
        SKBitmap mask = new(width, height, SKColorType.Gray8, SKAlphaType.Opaque);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte share = (byte)random.Next(256);
                mask.SetPixel(x, y, new SKColor(share, share, share));
            }
        }

        return mask;
    }
}
