namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>What came of one item of a batch.</summary>
/// <typeparam name="TDone">What an answer says of it.</typeparam>
/// <param name="Done">What the answer says of it.</param>
/// <param name="Pictures">Its pictures.</param>
internal sealed record MadeItem<TDone>(TDone Done, IReadOnlyList<ShownPicture> Pictures);
