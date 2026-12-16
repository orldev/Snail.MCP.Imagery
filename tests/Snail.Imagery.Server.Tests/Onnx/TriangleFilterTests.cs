using SkiaSharp;
using Snail.Imagery.Server.Adapters.Onnx;

namespace Snail.Imagery.Server.Tests.Onnx;

/// <summary>Pictures reach the network resized as those it was taught on; the colours expected here are Pillow's own.</summary>
public sealed class TriangleFilterTests
{
    [Theory]
    [InlineData(50, 31, 7, 5, new[] { 122, 36, 36 }, new[] { 128, 133, 130 }, new[] { 130, 125, 128 })]
    [InlineData(5, 4, 9, 6, new[] { 0, 0, 0 }, new[] { 94, 13, 11 }, new[] { 181, 31, 36 })]
    public void Resized_SmallerOrLarger_HasTheColoursOfPillow(int givenWidth, int givenHeight, int width, int height, int[] first, int[] middle, int[] last)
    {
        using SKBitmap picture = Patterned(givenWidth, givenHeight);

        float[] resized = TriangleFilter.Resized(picture, width, height);

        IsAt(resized, 0, first);
        IsAt(resized, (height / 2 * width) + (width / 2), middle);
        IsAt(resized, (width * height) - 1, last);
    }

    private static void IsAt(float[] resized, int pixel, int[] colour)
    {
        for (int channel = 0; channel < 3; channel++)
            Assert.Equal(colour[channel], resized[(pixel * 3) + channel]);
    }

    private static SKBitmap Patterned(int width, int height)
    {
        SKBitmap picture = new(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
                picture.SetPixel(x, y, new SKColor((byte)((x * 37) + (y * 11)), (byte)((x * x) + (y * 5)), (byte)(x * y * 3)));
        }

        return picture;
    }
}
