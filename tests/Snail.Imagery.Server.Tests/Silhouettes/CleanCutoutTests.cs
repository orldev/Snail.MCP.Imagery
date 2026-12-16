using SkiaSharp;
using Snail.Imagery.Server.Silhouettes;

namespace Snail.Imagery.Server.Tests.Silhouettes;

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
}
