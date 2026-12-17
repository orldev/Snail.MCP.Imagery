namespace Snail.MCP.Imagery.Domain.Batches;

/// <summary>A picture of a batch and the place of what is made from it.</summary>
/// <param name="Picture">The absolute path of the picture.</param>
/// <param name="File">Where the result goes.</param>
public sealed record PlacedPicture(string Picture, string File);
