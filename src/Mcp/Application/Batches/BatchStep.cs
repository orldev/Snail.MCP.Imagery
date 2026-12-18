using Snail.Sdk.Mcp.Hosting.Answers;

namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>What a batch does with each of its items.</summary>
/// <typeparam name="TItem">What one call is made for: a picture or a drawing.</typeparam>
/// <typeparam name="TDone">What an answer says of one that is done.</typeparam>
/// <param name="NameOf">What an answer calls an item that failed.</param>
/// <param name="FindAsync">Finds what an earlier call made of an item; null when it is to be done.</param>
/// <param name="RunAsync">Does one item.</param>
internal sealed record BatchStep<TItem, TDone>(
    Func<TItem, string> NameOf,
    Func<TItem, CancellationToken, Task<TDone?>> FindAsync,
    Func<TItem, CancellationToken, Task<Answer<MadeItem<TDone>>>> RunAsync)
    where TDone : class;
