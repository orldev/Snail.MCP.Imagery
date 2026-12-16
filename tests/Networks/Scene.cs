using SkiaSharp;

namespace Snail.Imagery.Testing;

/// <summary>A picture the networks of this folder can find things in.</summary>
internal static class Scene
{
    /// <summary>Writes a grey picture with a dark rectangle in every part of <paramref name="things"/>.</summary>
    /// <returns>The file, a PNG.</returns>
    public static string Write(string file, int width, int height, params SKRectI[] things)
    {
        using SKBitmap bitmap = new(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using SKCanvas canvas = new(bitmap);
        using SKPaint dark = new() { Color = new SKColor(20, 10, 0) };
        canvas.Clear(new SKColor(240, 240, 240));

        foreach (SKRectI thing in things)
            canvas.DrawRect(thing, dark);

        using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(file, data.ToArray());

        return file;
    }
}
