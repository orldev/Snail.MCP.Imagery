using System.Buffers;
using System.Numerics.Tensors;
using SkiaSharp;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>One channel of a part of a picture, its values from 0 to 1.</summary>
/// <remarks>
/// The values are rented from the shared pool and given back on disposal, and every pass works in place: a plane of a
/// photo is megabytes, and a new one for every step made a cutout of 1536×1024 allocate 133 MB, 44 planes, every one on
/// the large object heap. A channel takes four planes, so the channels go one after another and every pass spreads its
/// rows, or its columns, over the cores instead: each value is worked out as it was, only on another core.
/// </remarks>
internal sealed class Plane(int width, int height) : IDisposable
{
    /// <summary>Keeps a division by what may be nothing finite.</summary>
    private const float Trace = 1e-5f;

    /// <summary>The fewest columns one core blurs down the plane: narrower strips cost more to hand out than they save.</summary>
    private const int NarrowestStrip = 64;

    private readonly float[] _values = ArrayPool<float>.Shared.Rent(width * height);

    /// <summary>A channel of <paramref name="part"/> of a picture.</summary>
    public static Plane Of(SKBitmap picture, SKRectI part, int channel)
    {
        Plane plane = new(part.Width, part.Height);

        Parallel.For(0, part.Height, y =>
        {
            ReadOnlySpan<byte> pixels = RowOf(picture, part, y);
            Span<float> row = plane.Row(y);

            for (int x = 0; x < row.Length; x++)
                row[x] = pixels[(x * picture.BytesPerPixel) + channel] / 255f;
        });

        return plane;
    }

    /// <summary>A plane of the same values, to be changed without changing this one.</summary>
    public Plane Copied()
    {
        Plane copy = new(width, height);
        Values.CopyTo(copy.Values);

        return copy;
    }

    /// <summary>A plane of the mean around every pixel, <paramref name="reach"/> pixels to each side.</summary>
    public Plane Blurred(int reach)
    {
        Plane blurred = Copied();
        blurred.Blur(reach);

        return blurred;
    }

    /// <summary>Writes the values into a channel of <paramref name="part"/> of a picture, where <paramref name="share"/> is above zero.</summary>
    public void Write(SKBitmap picture, SKRectI part, int channel, Plane share) => Parallel.For(0, height, y =>
    {
        Span<byte> pixels = RowOf(picture, part, y);
        ReadOnlySpan<float> row = Row(y);
        ReadOnlySpan<float> shares = share.Row(y);

        for (int x = 0; x < row.Length; x++)
        {
            if (shares[x] > 0)
                pixels[(x * picture.BytesPerPixel) + channel] = (byte)((row[x] * 255) + 0.5f);
        }
    });

    /// <summary>Parts these colours into those of the thing and of the background behind it, in place of what was known of them so far.</summary>
    /// <param name="thing">What is known of the colours of the thing so far, and then what is known after.</param>
    /// <param name="background">The same of the colours of the background.</param>
    /// <param name="share">The share of every pixel that is the thing's.</param>
    /// <param name="blurredShare">The same, blurred as far as <paramref name="reach"/>.</param>
    /// <param name="reach">How far around a pixel to look.</param>
    public void Part(Plane thing, Plane background, Plane share, Plane blurredShare, int reach)
    {
        Parallel.For(0, height, RentedRow, (y, _, rented) =>
        {
            Span<float> behind = rented.AsSpan(0, width);
            TensorPrimitives.Multiply(thing.Row(y), share.Row(y), thing.Row(y));
            TensorPrimitives.Subtract(1f, share.Row(y), behind);
            TensorPrimitives.Multiply(behind, background.Row(y), background.Row(y));

            return rented;
        }, GiveBack);

        thing.Blur(reach);
        background.Blur(reach);

        Parallel.For(0, height, y => Settle(Row(y), share.Row(y), blurredShare.Row(y), thing.Row(y), background.Row(y)));
    }

    /// <summary>Gives the values back to the pool; the plane is not used after.</summary>
    public void Dispose() => ArrayPool<float>.Shared.Return(_values);

    private Span<float> Values => _values.AsSpan(0, width * height);

    private Span<float> Row(int y) => _values.AsSpan(y * width, width);

    private float[] RentedRow() => ArrayPool<float>.Shared.Rent(width);

    /// <summary>Puts the mean around every pixel in its place, by running sums along the rows and then down the columns.</summary>
    private void Blur(int reach)
    {
        using Plane rows = new(width, height);
        int strips = Math.Clamp(width / NarrowestStrip, 1, Environment.ProcessorCount);

        Parallel.For(0, height, y => BlurRow(Row(y), rows.Row(y), reach));
        Parallel.For(0, strips, strip =>
        {
            int left = width * strip / strips;
            BlurColumns(rows, left, (width * (strip + 1) / strips) - left, reach);
        });
    }

    /// <summary>Puts the mean down the columns of <paramref name="rows"/> from <paramref name="left"/> in their place.</summary>
    private void BlurColumns(Plane rows, int left, int count, int reach)
    {
        float[] rented = ArrayPool<float>.Shared.Rent(count);
        Span<float> sums = rented.AsSpan(0, count);
        sums.Clear();

        for (int y = -reach; y < height; y++)
        {
            if (y + reach < height)
                TensorPrimitives.Add(sums, rows.Row(y + reach).Slice(left, count), sums);

            if (y - reach - 1 >= 0)
                TensorPrimitives.Subtract(sums, rows.Row(y - reach - 1).Slice(left, count), sums);

            if (y >= 0)
                TensorPrimitives.Divide(sums, CountAround(y, height, reach), Row(y).Slice(left, count));
        }

        GiveBack(rented);
    }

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

    private static void GiveBack(float[] rented) => ArrayPool<float>.Shared.Return(rented);

    private static int CountAround(int position, int length, int reach) =>
        Math.Min(length - 1, position + reach) - Math.Max(0, position - reach) + 1;
}
