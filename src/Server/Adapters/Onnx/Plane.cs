using System.Numerics.Tensors;
using SkiaSharp;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>One channel of a part of a picture, its values from 0 to 1.</summary>
internal sealed class Plane(int width, int height)
{
    /// <summary>Keeps a division by what may be nothing finite.</summary>
    private const float Trace = 1e-5f;

    private readonly float[] _values = new float[width * height];

    /// <summary>A channel of <paramref name="part"/> of a picture.</summary>
    public static Plane Of(SKBitmap picture, SKRectI part, int channel)
    {
        Plane plane = new(part.Width, part.Height);

        for (int y = 0; y < part.Height; y++)
        {
            ReadOnlySpan<byte> pixels = RowOf(picture, part, y);
            Span<float> row = plane.Row(y);

            for (int x = 0; x < row.Length; x++)
                row[x] = pixels[(x * picture.BytesPerPixel) + channel] / 255f;
        }

        return plane;
    }

    /// <summary>Writes the values into a channel of <paramref name="part"/> of a picture, where <paramref name="share"/> is above zero.</summary>
    public void Write(SKBitmap picture, SKRectI part, int channel, Plane share)
    {
        for (int y = 0; y < height; y++)
        {
            Span<byte> pixels = RowOf(picture, part, y);
            ReadOnlySpan<float> row = Row(y);
            ReadOnlySpan<float> shares = share.Row(y);

            for (int x = 0; x < row.Length; x++)
            {
                if (shares[x] > 0)
                    pixels[(x * picture.BytesPerPixel) + channel] = (byte)((row[x] * 255) + 0.5f);
            }
        }
    }

    /// <summary>Parts these colours into those of the thing and of the background behind it.</summary>
    /// <param name="thing">What is known of the colours of the thing so far.</param>
    /// <param name="background">What is known of those of the background so far.</param>
    /// <param name="share">The share of every pixel that is the thing's.</param>
    /// <param name="blurredShare">The same, blurred as far as <paramref name="reach"/>.</param>
    /// <param name="reach">How far around a pixel to look.</param>
    public (Plane Thing, Plane Background) Parted(Plane thing, Plane background, Plane share, Plane blurredShare, int reach)
    {
        Plane ofThing = new(width, height);
        Plane ofBackground = new(width, height);

        for (int y = 0; y < height; y++)
        {
            TensorPrimitives.Multiply(thing.Row(y), share.Row(y), ofThing.Row(y));
            Span<float> behind = ofBackground.Row(y);
            TensorPrimitives.Subtract(1f, share.Row(y), behind);
            TensorPrimitives.Multiply(behind, background.Row(y), behind);
        }

        ofThing = ofThing.Blurred(reach);
        ofBackground = ofBackground.Blurred(reach);

        for (int y = 0; y < height; y++)
            Settle(Row(y), share.Row(y), blurredShare.Row(y), ofThing.Row(y), ofBackground.Row(y));

        return (ofThing, ofBackground);
    }

    /// <summary>The mean around every pixel, <paramref name="reach"/> pixels to each side, by running sums.</summary>
    public Plane Blurred(int reach)
    {
        Plane rows = new(width, height);
        Plane blurred = new(width, height);
        Span<float> sums = new float[width];

        for (int y = 0; y < height; y++)
            BlurRow(Row(y), rows.Row(y), reach);

        for (int y = -reach; y < height; y++)
        {
            if (y + reach < height)
                TensorPrimitives.Add(sums, rows.Row(y + reach), sums);

            if (y - reach - 1 >= 0)
                TensorPrimitives.Subtract(sums, rows.Row(y - reach - 1), sums);

            if (y >= 0)
                TensorPrimitives.Divide(sums, CountAround(y, height, reach), blurred.Row(y));
        }

        return blurred;
    }

    private Span<float> Row(int y) => _values.AsSpan(y * width, width);

    private static Span<byte> RowOf(SKBitmap picture, SKRectI part, int y) =>
        picture.GetPixelSpan().Slice(((part.Top + y) * picture.RowBytes) + (part.Left * picture.BytesPerPixel), part.Width * picture.BytesPerPixel);

    /// <summary>Gives every pixel the colour around it, and as much of its own difference from the mixture as is the thing's.</summary>
    private static void Settle(ReadOnlySpan<float> colours, ReadOnlySpan<float> share, ReadOnlySpan<float> blurredShare, Span<float> thing, Span<float> background)
    {
        for (int x = 0; x < colours.Length; x++)
        {
            float around = thing[x] / (blurredShare[x] + Trace);
            float behind = background[x] / (1 - blurredShare[x] + Trace);
            float rest = colours[x] - (share[x] * around) - ((1 - share[x]) * behind);

            thing[x] = Math.Clamp(around + (share[x] * rest), 0, 1);
            background[x] = behind;
        }
    }

    private static void BlurRow(ReadOnlySpan<float> row, Span<float> blurred, int reach)
    {
        float sum = 0;

        for (int x = -reach; x < row.Length; x++)
        {
            if (x + reach < row.Length)
                sum += row[x + reach];

            if (x - reach - 1 >= 0)
                sum -= row[x - reach - 1];

            if (x >= 0)
                blurred[x] = sum / CountAround(x, row.Length, reach);
        }
    }

    private static int CountAround(int position, int length, int reach) =>
        Math.Min(length - 1, position + reach) - Math.Max(0, position - reach) + 1;
}
