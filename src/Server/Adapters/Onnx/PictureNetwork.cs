using Microsoft.ML.OnnxRuntime;
using SkiaSharp;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>The half of SigLIP 2 that looks at pictures: those that look alike get vectors that lie close.</summary>
internal static class PictureNetwork
{
    /// <summary>The side of the square it was taught on, in pixels.</summary>
    private const int Side = 224;

    private const int Channels = 3;

    /// <summary>How many pictures it looks at together.</summary>
    /// <remarks>By 8 a process peaks at 0.75 GB, by 64 at 1.8, and a picture takes the same 22 ms (M5 Pro, 16.12.2026).</remarks>
    private const int Together = 8;

    /// <summary>The one vector for the whole picture; the other output has one for every patch of it.</summary>
    private const string WholePicture = "pooler_output";

    /// <summary>The colours of a picture as it takes them: a square, one plane per channel, from -1 to 1.</summary>
    /// <remarks>Squeezed into the square and not cut to it: so it was taught. What is transparent is on white, and a colour profile is applied.</remarks>
    public static float[] ColoursOf(SKBitmap picture)
    {
        using SKBitmap opaque = OnWhite(picture);
        float[] squeezed = TriangleFilter.Resized(opaque, Side, Side);
        float[] colours = new float[squeezed.Length];

        for (int pixel = 0; pixel < Side * Side; pixel++)
        {
            for (int channel = 0; channel < Channels; channel++)
                colours[(channel * Side * Side) + pixel] = (squeezed[(pixel * Channels) + channel] / 127.5f) - 1;
        }

        return colours;
    }

    /// <summary>A vector of length 1 for each of <paramref name="pictures"/>, in their order.</summary>
    public static IReadOnlyList<float[]> Embed(string file, IReadOnlyList<float[]> pictures)
    {
        using InferenceSession network = Networks.Open(file);

        return [.. pictures.Chunk(Together).SelectMany(some => Ask(network, some))];
    }

    private static IReadOnlyList<float[]> Ask(InferenceSession network, float[][] pictures)
    {
        using OrtValue input = Networks.Tensor([.. pictures.SelectMany(colours => colours)], pictures.Length, Channels, Side, Side);

        return UnitVectors.Of(network, input, WholePicture, pictures.Length);
    }

    private static SKBitmap OnWhite(SKBitmap picture)
    {
        SKBitmap opaque = new(new SKImageInfo(picture.Width, picture.Height, SKColorType.Rgba8888, SKAlphaType.Opaque, SKColorSpace.CreateSrgb()));
        using SKCanvas canvas = new(opaque);
        using SKImage image = SKImage.FromBitmap(picture);

        canvas.Clear(SKColors.White);
        canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default);
        canvas.Flush();

        return opaque;
    }
}
