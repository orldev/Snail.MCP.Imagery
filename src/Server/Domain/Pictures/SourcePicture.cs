using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Domain.Pictures;

/// <summary>A picture a client sent, as far as its file says without being decoded.</summary>
/// <param name="Width">Width in pixels, the right way up.</param>
/// <param name="Height">Height in pixels, the right way up.</param>
/// <param name="Hash">The SHA-256 of the file, which tells one picture from another.</param>
internal sealed record SourcePicture(int Width, int Height, string Hash)
{
    /// <summary>Why the server does not take <paramref name="picture"/>; null when it does.</summary>
    /// <param name="picture">The picture; null when its file is not one.</param>
    /// <param name="name">What a refusal calls it.</param>
    public static ImageryRefusal? ProblemOf(SourcePicture? picture, string name = "The picture")
    {
        if (picture is null)
            return Refusals.Arguments($"{name} cannot be read.", "Send a whole PNG, JPEG or WebP file.");

        if (Math.Min(picture.Width, picture.Height) < ImageryLimits.LeastPictureSide)
            return Refusals.Arguments($"{name} is {picture.Width}x{picture.Height}; a side is at least {ImageryLimits.LeastPictureSide} pixels.");

        return (long)picture.Width * picture.Height > ImageryLimits.MostPicturePixels
            ? Refusals.Arguments($"{name} is {picture.Width}x{picture.Height}; the most is {ImageryLimits.MostPicturePixels} pixels.", "Send a smaller one.")
            : null;
    }
}
