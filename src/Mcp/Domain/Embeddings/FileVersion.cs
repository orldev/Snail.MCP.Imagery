namespace Snail.MCP.Imagery.Domain.Embeddings;

/// <summary>What tells a picture from what it was before: a file of the same version is taken for the same picture.</summary>
/// <param name="Bytes">Its size.</param>
/// <param name="ChangedAt">When it was last written.</param>
public readonly record struct FileVersion(long Bytes, DateTime ChangedAt);
