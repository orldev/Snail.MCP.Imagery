namespace Snail.MCP.Imagery.Domain.Embeddings;

/// <summary>A text in a file of vectors.</summary>
/// <param name="Text">The words.</param>
/// <param name="Vector">The vector, of length 1.</param>
public sealed record KeptText(string Text, ReadOnlyMemory<float> Vector);
