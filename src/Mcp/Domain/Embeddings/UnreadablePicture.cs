namespace Snail.MCP.Imagery.Domain.Embeddings;

/// <summary>A picture that has no vector.</summary>
/// <param name="File">Its absolute path.</param>
/// <param name="Reason">Why it has none.</param>
public sealed record UnreadablePicture(string File, string Reason);
