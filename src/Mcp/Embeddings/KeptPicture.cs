namespace Snail.MCP.Imagery.Embeddings;

/// <summary>A picture in a file of vectors.</summary>
/// <param name="File">Its absolute path.</param>
/// <param name="Vector">The vector, of length 1.</param>
public sealed record KeptPicture(string File, ReadOnlyMemory<float> Vector);
