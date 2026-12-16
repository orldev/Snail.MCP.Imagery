using System.Security.Cryptography;
using SkiaSharp;
using Snail.Imagery.Server.Domain.Pictures;

namespace Snail.Imagery.Server.Adapters.Pictures;

/// <summary>Reads what a file that was sent says of itself.</summary>
internal static class SourceFile
{
    /// <summary>What the file at <paramref name="path"/> says; null when it is not a picture.</summary>
    public static SourcePicture? Read(string path)
    {
        using SKCodec? codec = SKCodec.Create(path);

        if (codec is null)
            return null;

        using FileStream file = File.OpenRead(path);
        PictureSize size = UprightPicture.SizeOf(codec);

        return new SourcePicture(size.Width, size.Height, Convert.ToHexStringLower(SHA256.HashData(file)));
    }
}
