namespace Snail.MCP.Imagery.Domain.Embeddings;

/// <summary>The vector of a picture and what the picture was when it was made.</summary>
/// <param name="File">The absolute path of the picture.</param>
/// <param name="Version">Its version, taken before it was read: one that changed meanwhile is made anew the next time.</param>
/// <param name="Vector">The vector.</param>
public sealed record VersionedVector(string File, FileVersion Version, ReadOnlyMemory<float> Vector);
