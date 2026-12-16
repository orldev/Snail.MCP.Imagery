namespace Snail.MCP.Imagery.Domain.Embeddings;

/// <summary>A model that makes vectors; those of two models do not compare.</summary>
/// <param name="Name">The name of the model.</param>
/// <param name="Revision">The revision of its weights.</param>
public sealed record EmbeddingModel(string Name, string Revision);
