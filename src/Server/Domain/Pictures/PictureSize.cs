namespace Snail.Imagery.Server.Domain.Pictures;

/// <summary>The size of a picture.</summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
internal readonly record struct PictureSize(int Width, int Height);
