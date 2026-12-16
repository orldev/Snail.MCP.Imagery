using System.Numerics.Tensors;
using SkiaSharp;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>Resizes a picture as Pillow's bilinear filter does, which is how the pictures a network was taught on were resized.</summary>
/// <remarks>
/// Skia's own way is softer: on 64 photos its vectors agreed with those of the original preparation to 0.989, and 7 photos
/// got another nearest neighbour. Pillow rounds to whole colours after each direction, and so does this: without that the
/// vectors agreed to 0.9994 (16.12.2026).
/// </remarks>
internal static class TriangleFilter
{
    private const int Channels = 3;

    /// <summary>The whole colours of an opaque <paramref name="picture"/> at <paramref name="width"/> by <paramref name="height"/>, from 0 to 255: row by row, red, green and blue of each pixel together.</summary>
    public static float[] Resized(SKBitmap picture, int width, int height)
    {
        int length = width * Channels;
        float[] narrowed = Narrowed(picture, width);
        float[] resized = new float[height * length];

        foreach ((int y, Share share) in SharesOf(picture.Height, height).Index())
        {
            Span<float> row = resized.AsSpan(y * length, length);

            foreach ((int index, float weight) in share.Weights.Index())
                TensorPrimitives.MultiplyAdd(narrowed.AsSpan((share.First + index) * length, length), weight, row, row);

            Round(row);
        }

        return resized;
    }

    /// <summary>The picture at its own height and another width.</summary>
    private static float[] Narrowed(SKBitmap picture, int width)
    {
        Share[] shares = SharesOf(picture.Width, width);
        float[] narrowed = new float[picture.Height * width * Channels];

        for (int y = 0; y < picture.Height; y++)
        {
            ReadOnlySpan<byte> pixels = picture.GetPixelSpan().Slice(y * picture.RowBytes, picture.Width * picture.BytesPerPixel);
            Span<float> row = narrowed.AsSpan(y * width * Channels, width * Channels);

            for (int x = 0; x < width; x++)
                Mix(pixels[(shares[x].First * picture.BytesPerPixel)..], picture.BytesPerPixel, shares[x].Weights, row.Slice(x * Channels, Channels));

            Round(row);
        }

        return narrowed;
    }

    private static void Round(Span<float> colours) => TensorPrimitives.Round(colours, MidpointRounding.AwayFromZero, colours);

    private static void Mix(ReadOnlySpan<byte> pixels, int step, float[] weights, Span<float> mixed)
    {
        for (int index = 0; index < weights.Length; index++)
        {
            for (int channel = 0; channel < Channels; channel++)
                mixed[channel] += pixels[(index * step) + channel] * weights[index];
        }
    }

    /// <summary>What each of <paramref name="wanted"/> pixels takes from the <paramref name="given"/> ones: the nearest most, those a pixel's width away nothing.</summary>
    private static Share[] SharesOf(int given, int wanted)
    {
        double scale = (double)given / wanted;
        double reach = Math.Max(scale, 1);

        return [.. Enumerable.Range(0, wanted).Select(position => ShareOf((position + 0.5) * scale, reach, given))];
    }

    private static Share ShareOf(double centre, double reach, int given)
    {
        int first = Math.Max(0, (int)(centre - reach + 0.5));
        int end = Math.Min(given, (int)(centre + reach + 0.5));
        float[] weights = [.. Enumerable.Range(first, end - first).Select(pixel => (float)Math.Max(0, 1 - Math.Abs((pixel + 0.5 - centre) / reach)))];

        TensorPrimitives.Divide(weights, TensorPrimitives.Sum(weights), weights);

        return new Share(first, weights);
    }

    /// <summary>The pixels one pixel is mixed from: the first of them and the weight of each, which add up to one.</summary>
    private readonly record struct Share(int First, float[] Weights);
}
