namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>Pictures somebody wants larger.</summary>
/// <param name="Pictures">The pictures, or the folders they lie in.</param>
/// <param name="Folder">Where the larger ones go.</param>
/// <param name="Scale">How many times larger their sides become.</param>
public sealed record EnlargementBatchParameters(IReadOnlyList<string> Pictures, string Folder, int Scale) : BatchParameters(Pictures, Folder);
