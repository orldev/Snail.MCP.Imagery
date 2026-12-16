using System.Numerics.Tensors;
using Microsoft.ML.OnnxRuntime;
using SkiaSharp;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>BiRefNet: finds the subject of a picture.</summary>
internal static class SubjectNetwork
{
    /// <summary>The side of the square it was taught on, in pixels.</summary>
    private const int Side = 1024;

    /// <summary>Below this its surest point is no subject, and stretching would make one out of noise.</summary>
    private const float MinSure = 0.5f;

    private static readonly float[] Mean = [0.485f, 0.456f, 0.406f];

    private static readonly float[] Deviation = [0.229f, 0.224f, 0.225f];

    /// <summary>The subject of <paramref name="picture"/>; nothing when it shows none.</summary>
    public static IEnumerable<DetectedObject> Find(string file, SKBitmap picture)
    {
        SKRect whole = SKRect.Create(picture.Width, picture.Height);
        using SKBitmap shown = Masks.PartOf(picture, whole, Side, Side);
        using SKBitmap? found = Ask(file, shown);

        if (found is null)
            return [];

        SKBitmap mask = Masks.Laid(found, picture, whole, whole);

        return [new DetectedObject(1, mask, Masks.CoverageOf(mask, SKRectI.Round(whole)), null)];
    }

    private static SKBitmap? Ask(string file, SKBitmap shown)
    {
        using InferenceSession network = Networks.Open(file);
        using OrtValue input = Networks.Tensor(ColoursOf(shown), 1, 3, Side, Side);
        using RunOptions run = new();
        using IDisposableReadOnlyCollection<OrtValue> outputs = network.Run(run, network.InputNames, [input], network.OutputNames);

        return Stretched(outputs[0].GetTensorDataAsSpan<float>());
    }

    /// <summary>The colours as it takes them: one plane per channel, evened out by the figures it was taught with.</summary>
    private static float[] ColoursOf(SKBitmap shown)
    {
        ReadOnlySpan<byte> pixels = shown.GetPixelSpan();
        float[] colours = new float[Side * Side * 3];

        for (int pixel = 0; pixel < Side * Side; pixel++)
        {
            for (int channel = 0; channel < 3; channel++)
                colours[(channel * Side * Side) + pixel] = ((pixels[(pixel * 4) + channel] / 255f) - Mean[channel]) / Deviation[channel];
        }

        return colours;
    }

    /// <summary>Its answer as a mask, the faintest point black and the surest white; null when it found nothing.</summary>
    private static SKBitmap? Stretched(ReadOnlySpan<float> answer)
    {
        float[] sure = new float[answer.Length];
        TensorPrimitives.Sigmoid(answer, sure);
        float least = TensorPrimitives.Min(sure);
        float most = TensorPrimitives.Max(sure);

        if (most < MinSure)
            return null;

        float range = Math.Max(most - least, float.Epsilon);
        SKBitmap mask = Masks.Empty(Side, Side);
        Span<byte> pixels = mask.GetPixelSpan();

        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
                pixels[(y * mask.RowBytes) + x] = (byte)((sure[(y * Side) + x] - least) / range * byte.MaxValue);
        }

        return mask;
    }
}
