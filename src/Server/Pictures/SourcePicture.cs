using System.Security.Cryptography;
using SkiaSharp;

namespace Snail.Imagery.Server.Pictures;

/// <summary>A picture a client sent, as far as its file says without being decoded.</summary>
/// <param name="Width">Width in pixels, the right way up.</param>
/// <param name="Height">Height in pixels, the right way up.</param>
/// <param name="Hash">The SHA-256 of the file, which tells one picture from another.</param>
internal sealed record SourcePicture(int Width, int Height, string Hash)
{
    /// <summary>What the file at <paramref name="path"/> says; null when it is not a picture.</summary>
    public static SourcePicture? Of(string path)
    {
        using SKCodec? codec = SKCodec.Create(path);

        if (codec is null)
            return null;

        using FileStream file = File.OpenRead(path);
        SKSizeI size = UprightPicture.SizeOf(codec);

        return new SourcePicture(size.Width, size.Height, Convert.ToHexStringLower(SHA256.HashData(file)));
    }
}
