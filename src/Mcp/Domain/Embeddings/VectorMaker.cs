namespace Snail.MCP.Imagery.Domain.Embeddings;

/// <summary>What makes vectors; those of two makers do not compare.</summary>
/// <param name="Model">The name of the model.</param>
/// <param name="Revision">The revision of its weights.</param>
public sealed record VectorMaker(string Model, string Revision);
