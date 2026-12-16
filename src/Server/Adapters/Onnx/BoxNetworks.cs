using Microsoft.ML.OnnxRuntime;
using SkiaSharp;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>Segment Anything: one network looks at the picture once, the other outlines the thing in each box.</summary>
internal static class BoxNetworks
{
    /// <summary>The frame it looks at, in pixels.</summary>
    /// <remarks>
    /// These files take no other, though they say they do: given a lower frame, they lay the outlines squashed (found in
    /// Keynex, 16.12.2026). A part of other proportions leaves the rest of the frame black.
    /// </remarks>
    private const int FrameWidth = 1024;

    private const int FrameHeight = 684;

    /// <summary>The side of the earlier guess it can be given; it is given an empty one.</summary>
    private const int GuessSide = 256;

    /// <summary>How much around the boxes it is shown, as a share of the part they take.</summary>
    private const float Surroundings = 0.1f;

    /// <summary>How many times as wide and as high as the largest box the part it is shown is at least.</summary>
    /// <remarks>
    /// Shown one window of a car and little else, it doubts what it finds and gives a blurred outline. Over the windows, a
    /// lamp and a wheel, the half-tones of the outlines fell several times up to four and no further past it (16.12.2026).
    /// </remarks>
    private const float LeastView = 4;

    /// <summary>How far an outline may run over its box on every side, as a share of the longer side of the box.</summary>
    private const float Overrun = 0.4f;

    /// <summary>A thing that fills less of its box is none.</summary>
    private const double LeastCoverage = 0.01;

    /// <summary>How steeply its doubt turns into the softness of an edge.</summary>
    private const float EdgeSteepness = 64;

    /// <summary>Holes narrower than this are filled, in pixels of the frame.</summary>
    private const int Holes = 5;

    /// <summary>Slivers narrower than this are dropped, in pixels of the frame.</summary>
    private const int Slivers = 3;

    /// <summary>How much surer it must be of another box for that outline to be taken over the one of the box as given.</summary>
    /// <remarks>Over 48 boxes shaken by a fifth of their size the worst match rose from 26 % to 60 %; a smaller margin spoiled sound boxes (16.12.2026).</remarks>
    private const float SurerBy = 0.05f;

    /// <summary>How else a box is tried: how far each edge goes out, as a share of the size of the box; below zero it goes in.</summary>
    private static readonly SKRect[] Allowances =
    [
        new(0.06f, 0.06f, 0.06f, 0.06f),
        new(0.12f, 0, 0, 0), new(0, 0.12f, 0, 0), new(0, 0, 0.12f, 0), new(0, 0, 0, 0.12f),
        new(0.2f, 0, 0, 0), new(0, 0.2f, 0, 0), new(0, 0, 0.2f, 0), new(0, 0, 0, 0.2f),
        new(-0.12f, 0, 0, 0), new(0, -0.12f, 0, 0), new(0, 0, -0.12f, 0), new(0, 0, 0, -0.12f)
    ];

    private static readonly string[] Inputs = ["image_embeddings", "point_coords", "point_labels", "mask_input", "has_mask_input", "orig_im_size"];

    private static readonly string[] Outputs = ["masks", "iou_predictions"];

    /// <summary>The things in <paramref name="boxes"/> of <paramref name="picture"/>, numbered as the boxes; a box with nothing in it has none.</summary>
    public static IEnumerable<FoundThing> Find(string looking, string outlining, SKBitmap picture, IReadOnlyList<PictureBox> boxes)
    {
        List<SKRect> places = [.. boxes.Select(box => PlaceOf(box, picture))];
        SKRect part = ViewOf(places, picture.Width, picture.Height);
        float scale = Math.Min(FrameWidth / part.Width, FrameHeight / part.Height);
        SKRect frame = SKRect.Create(part.Left, part.Top, FrameWidth / scale, FrameHeight / scale);
        using RunOptions run = new();
        using IDisposableReadOnlyCollection<OrtValue> look = LookAt(looking, picture, frame, run);
        using InferenceSession outliner = Networks.Open(outlining);

        for (int index = 0; index < places.Count; index++)
        {
            SKRect place = places[index];
            SKRect box = new((place.Left - part.Left) * scale, (place.Top - part.Top) * scale, (place.Right - part.Left) * scale, (place.Bottom - part.Top) * scale);
            Outline outline = Surest(outliner, run, look[0], box);
            using SKBitmap found = MaskOf(outline);
            float overrun = Overrun * Math.Max(place.Width, place.Height);
            SKBitmap mask = Masks.Laid(found, picture, frame, SKRect.Inflate(place, overrun, overrun));
            double coverage = Masks.CoverageOf(mask, SKRectI.Round(place));

            if (coverage >= LeastCoverage)
                yield return new FoundThing(index + 1, mask, coverage, Math.Clamp(outline.Sureness, 0, 1));
            else
                mask.Dispose();
        }
    }

    /// <summary>The part of a picture of that size the network is shown to find things in <paramref name="places"/>.</summary>
    public static SKRect ViewOf(IReadOnlyList<SKRect> places, int width, int height)
    {
        SKRect view = places.Aggregate(SKRect.Union);
        float leastWidth = LeastView * places.Max(place => place.Width);
        float leastHeight = LeastView * places.Max(place => place.Height);

        view.Inflate(Surroundings * view.Width, Surroundings * view.Height);
        view.Inflate(Math.Max(0, (leastWidth - view.Width) / 2), Math.Max(0, (leastHeight - view.Height) / 2));
        view.Intersect(SKRect.Create(width, height));

        return view;
    }

    private static IDisposableReadOnlyCollection<OrtValue> LookAt(string looking, SKBitmap picture, SKRect frame, RunOptions run)
    {
        using SKBitmap shown = Masks.PartOf(picture, frame, FrameWidth, FrameHeight);
        using InferenceSession network = Networks.Open(looking);
        using OrtValue input = Networks.Tensor(ColoursOf(shown), FrameHeight, FrameWidth, 3);

        return network.Run(run, network.InputNames, [input], network.OutputNames);
    }

    /// <summary>The outline of the box as given, or of another one it is clearly surer of.</summary>
    private static Outline Surest(InferenceSession outliner, RunOptions run, OrtValue look, SKRect box)
    {
        Outline given = OutlineOf(outliner, run, look, box);
        Outline other = Allowances
            .Select(allowance => new SKRect(
                box.Left - (allowance.Left * box.Width),
                box.Top - (allowance.Top * box.Height),
                box.Right + (allowance.Right * box.Width),
                box.Bottom + (allowance.Bottom * box.Height)))
            .Select(tried => OutlineOf(outliner, run, look, tried))
            .MaxBy(outline => outline.Sureness)!;

        return other.Sureness > given.Sureness + SurerBy ? other : given;
    }

    /// <remarks>The labels 2 and 3 are the corners of a box, and -1 the padding it was taught with.</remarks>
    private static Outline OutlineOf(InferenceSession outliner, RunOptions run, OrtValue look, SKRect box)
    {
        using OrtValue corners = Networks.Tensor([box.Left, box.Top, box.Right, box.Bottom, 0, 0], 1, 3, 2);
        using OrtValue labels = Networks.Tensor([2, 3, -1], 1, 3);
        using OrtValue guess = Networks.Tensor(new float[GuessSide * GuessSide], 1, 1, GuessSide, GuessSide);
        using OrtValue hasGuess = Networks.Tensor([0], 1);
        using OrtValue size = Networks.Tensor([FrameHeight, FrameWidth], 2);
        using IDisposableReadOnlyCollection<OrtValue> outputs = outliner.Run(run, Inputs, [look, corners, labels, guess, hasGuess, size], Outputs);

        return new Outline(outputs[0].GetTensorDataAsSpan<float>().ToArray(), outputs[1].GetTensorDataAsSpan<float>()[0]);
    }

    /// <summary>An outline as a mask of the frame, its small holes filled and its thin slivers dropped.</summary>
    private static SKBitmap MaskOf(Outline outline)
    {
        using SKBitmap rough = Masks.Empty(FrameWidth, FrameHeight);
        Span<byte> pixels = rough.GetPixelSpan();

        for (int y = 0; y < FrameHeight; y++)
        {
            for (int x = 0; x < FrameWidth; x++)
                pixels[(y * rough.RowBytes) + x] = (byte)Math.Clamp(128 + (outline.Doubts[(y * FrameWidth) + x] * EdgeSteepness), 0, 255);
        }

        SKBitmap mended = Masks.Empty(FrameWidth, FrameHeight);
        using SKCanvas canvas = new(mended);
        using SKImageFilter filled = SKImageFilter.CreateDilate(Holes, Holes);
        using SKImageFilter narrowed = SKImageFilter.CreateErode(Holes + Slivers, Holes + Slivers, filled);
        using SKImageFilter restored = SKImageFilter.CreateDilate(Slivers, Slivers, narrowed);
        using SKPaint paint = new() { ImageFilter = restored };
        using SKImage image = SKImage.FromBitmap(rough);
        canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default, paint);

        return mended;
    }

    /// <summary>The colours as it takes them: row by row, 0 to 255; it evens them out itself.</summary>
    private static float[] ColoursOf(SKBitmap shown)
    {
        ReadOnlySpan<byte> pixels = shown.GetPixelSpan();
        float[] colours = new float[FrameWidth * FrameHeight * 3];

        for (int pixel = 0; pixel < FrameWidth * FrameHeight; pixel++)
        {
            for (int channel = 0; channel < 3; channel++)
                colours[(pixel * 3) + channel] = pixels[(pixel * 4) + channel];
        }

        return colours;
    }

    private static SKRect PlaceOf(PictureBox box, SKBitmap picture) => new(
        (float)box.Left * picture.Width,
        (float)box.Top * picture.Height,
        (float)box.Right * picture.Width,
        (float)box.Bottom * picture.Height);

    /// <summary>What it takes for the thing in a box: a number per pixel of the frame, above zero where the thing is, and how sure it is of the whole.</summary>
    private sealed record Outline(float[] Doubts, float Sureness);
}
