namespace Snail.MCP.Imagery.Domain.History;

/// <summary>How finished work was done.</summary>
/// <param name="Works">The works, the newest first; those behind one file begin with the one that made it.</param>
public sealed record HistoryList(IReadOnlyList<PastWork> Works)
{
    /// <summary>Why there is no work: an empty history and a search that fits nothing are different facts; null when there is work.</summary>
    public string? Note { get; init; }
}
