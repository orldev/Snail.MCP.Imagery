
namespace Snail.Imagery.Server.Domain.Pictures;

/// <summary>What a file that came of work holds.</summary>
internal enum PictureKind
{
    /// <summary>The PNG that was asked for: a drawn or larger picture, or a thing on transparency.</summary>
    Original,

    /// <summary>A small JPEG of it.</summary>
    Preview,

    /// <summary>The grey PNG a thing was cut out by.</summary>
    Mask
}
