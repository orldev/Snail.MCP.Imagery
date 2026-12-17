namespace Snail.MCP.Imagery.Domain.Embeddings;

/// <summary>A picture a search found.</summary>
/// <param name="File">Its absolute path.</param>
/// <param name="Similarity">The cosine between it and what was looked for: the larger, the more alike.</param>
public sealed record FoundPicture(string File, double Similarity);
