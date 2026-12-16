using SkiaSharp;
using Snail.Imagery.Server.Domain.Pictures;

namespace Snail.Imagery.Server.Adapters.Pictures;

/// <summary>Decodes a picture the right way up: a phone stores it lying and writes down how to turn it.</summary>
internal static class UprightPicture
{
    /// <summary>The size of the picture once it is turned.</summary>
    public static PictureSize SizeOf(SKCodec codec)
    {
        SKSizeI size = codec.Info.Size;

        return IsLying(codec.EncodedOrigin) ? new PictureSize(size.Height, size.Width) : new PictureSize(size.Width, size.Height);
    }

    /// <summary>The picture at <paramref name="path"/>, its colours not multiplied by its transparency; null when it cannot be decoded whole.</summary>
    public static SKBitmap? Read(string path)
    {
        using SKCodec? codec = SKCodec.Create(path);

        if (codec is null)
            return null;

        SKBitmap stored = new(InfoOf(new PictureSize(codec.Info.Width, codec.Info.Height), codec.Info));

        if (codec.GetPixels(stored.Info, stored.GetPixels()) != SKCodecResult.Success)
        {
            stored.Dispose();

            return null;
        }

        if (codec.EncodedOrigin == SKEncodedOrigin.TopLeft)
            return stored;

        using (stored)
            return Turned(stored, codec);
    }

    private static SKBitmap Turned(SKBitmap stored, SKCodec codec)
    {
        SKImageInfo info = InfoOf(SizeOf(codec), codec.Info);
        using SKSurface surface = SKSurface.Create(info.WithAlphaType(SKAlphaType.Premul));
        using SKImage image = SKImage.FromBitmap(stored);
        SKBitmap upright = new(info);

        surface.Canvas.SetMatrix(TurnOf(codec.EncodedOrigin, stored.Width, stored.Height));
        surface.Canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default);
        surface.ReadPixels(info, upright.GetPixels(), upright.RowBytes, 0, 0);

        return upright;
    }

    private static SKImageInfo InfoOf(PictureSize size, SKImageInfo stored)
    {
        SKAlphaType transparency = stored.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Unpremul;

        return new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, transparency, stored.ColorSpace);
    }

    private static bool IsLying(SKEncodedOrigin origin) =>
        origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

    private static SKMatrix TurnOf(SKEncodedOrigin origin, int width, int height) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),
        _ => SKMatrix.Identity
    };
}
