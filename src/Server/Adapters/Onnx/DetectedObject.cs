using SkiaSharp;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>A thing found in a picture.</summary>
/// <param name="Number">The number of its box, or 1 for the subject.</param>
/// <param name="Mask">A grey bitmap as large as the picture, white where the thing is; whoever takes it disposes it.</param>
/// <param name="Coverage">The share of its box it fills, or of the picture.</param>
/// <param name="Sureness">How sure the model is; null when it does not say.</param>
internal sealed record DetectedObject(int Number, SKBitmap Mask, double Coverage, double? Sureness);
