namespace Snail.MCP.Imagery.Domain.Batches;

/// <summary>A drawing of a batch as somebody asks for it; what it leaves out is as for the whole batch.</summary>
/// <param name="Name">The name of its file in the folder of the batch.</param>
/// <param name="Prompt">The picture in words.</param>
/// <param name="Count">How many pictures to draw of it.</param>
/// <param name="Seeds">The seeds, one picture each.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
public sealed record WantedDrawing(string Name, string Prompt, int? Count = null, IReadOnlyList<int>? Seeds = null, int? Width = null, int? Height = null);
