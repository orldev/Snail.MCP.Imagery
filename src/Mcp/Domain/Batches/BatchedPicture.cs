namespace Snail.MCP.Imagery.Domain.Batches;

/// <summary>A picture of a batch that is done.</summary>
/// <param name="Picture">The absolute path of the picture.</param>
/// <param name="File">The absolute path of what was made from it.</param>
/// <param name="Mask">The absolute path of the mask; null when none was asked for.</param>
/// <param name="IsSkipped">Whether it was done by an earlier call already.</param>
public sealed record BatchedPicture(string Picture, string File, string? Mask, bool IsSkipped);
