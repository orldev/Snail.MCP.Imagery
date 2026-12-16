using SkiaSharp;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Adapters.Pictures;

/// <summary>A photo laid out on a sheet as large as the picture that is drawn from it.</summary>
/// <remarks>mflux stretches every photo to the size of the picture: one of another shape would show the model a thing out of proportion.</remarks>
internal static class FittedPhoto
{
    private const int Quality = 100;

    /// <summary>Writes the photo at <paramref name="path"/> to <paramref name="file"/> as a PNG of <paramref name="size"/>, whole, upright and on white; false when it cannot be decoded.</summary>
    public static bool TryWrite(string path, PictureSize size, string file)
    {
        using SKBitmap? photo = UprightPicture.Read(path);

        if (photo is null)
            return false;

        using SKBitmap sheet = new(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Opaque, SKColorSpace.CreateSrgb()));
        using SKCanvas canvas = new(sheet);
        using SKImage whole = SKImage.FromBitmap(photo);

        canvas.Clear(SKColors.White);
        canvas.DrawImage(whole, PlaceOf(photo, size), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        canvas.Flush();
        using SKData data = sheet.Encode(SKEncodedImageFormat.Png, Quality);
        using FileStream stream = File.Create(file);

        data.SaveTo(stream);

        return true;
    }

    /// <remarks>A margin under one step of the sides is the rounding of the size and not another shape: filled, or the model would draw its white edge.</remarks>
    private static SKRect PlaceOf(SKBitmap photo, PictureSize size)
    {
        float scale = Math.Min((float)size.Width / photo.Width, (float)size.Height / photo.Height);
        float right = size.Width - photo.Width * scale;
        float bottom = size.Height - photo.Height * scale;

        return right < DrawingLimits.SideStep && bottom < DrawingLimits.SideStep
            ? SKRect.Create(size.Width, size.Height)
            : SKRect.Create(right / 2, bottom / 2, size.Width - right, size.Height - bottom);
    }
}
