using Snail.MCP.Imagery.Domain.Drawings;

namespace Snail.MCP.Imagery.Domain.Batches;

/// <summary>A drawing of a batch that is done.</summary>
/// <param name="Name">The name it was asked for under.</param>
/// <param name="Pictures">Its pictures.</param>
/// <param name="IsSkipped">Whether it was done by an earlier call already.</param>
public sealed record BatchedDrawing(string Name, IReadOnlyList<SavedPicture> Pictures, bool IsSkipped);
