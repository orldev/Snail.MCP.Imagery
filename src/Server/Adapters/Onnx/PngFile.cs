using SkiaSharp;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>Writes a PNG fast rather than small: the files live for a day.</summary>
internal static class PngFile
{
    private static readonly SKPngEncoderOptions Fast = new(SKPngEncoderFilterFlags.Sub, zLibLevel: 4);

    /// <summary>Writes <paramref name="picture"/> to <paramref name="file"/>.</summary>
    /// <exception cref="InvalidOperationException">It could not be encoded.</exception>
    public static void Write(SKBitmap picture, string file)
    {
        using SKPixmap pixels = picture.PeekPixels();
        using SKData data = pixels.Encode(Fast) ?? throw new InvalidOperationException($"A PNG of {picture.Width}x{picture.Height} could not be made.");
        using FileStream stream = File.Create(file);

        data.SaveTo(stream);
    }
}
