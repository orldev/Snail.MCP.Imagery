namespace Snail.MCP.Imagery.Domain.Batches;

/// <summary>What a batch ends with.</summary>
/// <typeparam name="T">What is done of each of its items.</typeparam>
/// <param name="Folder">The absolute path of the folder the results lie in.</param>
/// <param name="Made">How many items were done now.</param>
/// <param name="Skipped">How many an earlier call had done already.</param>
/// <param name="FailedInAll">How many items nothing came of.</param>
/// <param name="Done">The first items that are done, and their results.</param>
/// <param name="Failed">The first items that failed, and why.</param>
/// <param name="Shown">The results the small copies beside the answer are of, in their order.</param>
public sealed record BatchResult<T>(
    string Folder,
    int Made,
    int Skipped,
    int FailedInAll,
    IReadOnlyList<T> Done,
    IReadOnlyList<FailedItem> Failed,
    IReadOnlyList<string> Shown);
