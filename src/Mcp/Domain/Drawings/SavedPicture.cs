namespace Snail.MCP.Imagery.Domain.Drawings;

/// <summary>A picture saved on this machine.</summary>
/// <param name="File">Its absolute path.</param>
/// <param name="Seed">The seed it was drawn from.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
public sealed record SavedPicture(string File, int Seed, int Width, int Height);
