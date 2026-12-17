namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>A picture that was made, and what there is to show of it.</summary>
/// <param name="File">Its absolute path.</param>
/// <param name="Preview">A small copy of it.</param>
internal sealed record ShownPicture(string File, ReadOnlyMemory<byte> Preview);
