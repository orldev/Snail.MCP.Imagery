using SkiaSharp;

namespace Snail.Imagery.Server.Adapters.Pictures;

/// <summary>The small JPEG of a picture, what is transparent shown as a checkerboard.</summary>
internal static class Preview
{
    private const int Side = 512;

    private const int Quality = 80;

    private const int Square = 16;

    private static readonly SKColor Light = new(0xFF, 0xFF, 0xFF);

    private static readonly SKColor Dark = new(0xD0, 0xD0, 0xD0);

    /// <summary>Writes the preview of <paramref name="picture"/> to <paramref name="file"/>.</summary>
    public static void Write(SKBitmap picture, string file)
    {
        float scale = Math.Min(1f, (float)Side / Math.Max(picture.Width, picture.Height));
        SKImageInfo size = new(Math.Max(1, (int)(picture.Width * scale)), Math.Max(1, (int)(picture.Height * scale)), SKColorType.Rgba8888, SKAlphaType.Opaque);
        using SKBitmap small = new(size);
        using SKCanvas canvas = new(small);
        using SKImage whole = SKImage.FromBitmap(picture);

        if (picture.AlphaType != SKAlphaType.Opaque)
            DrawCheckerboard(canvas, size);

        canvas.DrawImage(whole, SKRect.Create(size.Width, size.Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using SKData data = small.Encode(SKEncodedImageFormat.Jpeg, Quality);
        using FileStream stream = File.Create(file);

        data.SaveTo(stream);
    }

    private static void DrawCheckerboard(SKCanvas canvas, SKImageInfo size)
    {
        using SKPaint dark = new() { Color = Dark };
        canvas.Clear(Light);

        for (int y = 0; y * Square < size.Height; y++)
        {
            for (int x = y % 2; x * Square < size.Width; x += 2)
                canvas.DrawRect(x * Square, y * Square, Square, Square, dark);
        }
    }
}
