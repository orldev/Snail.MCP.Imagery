namespace Snail.MCP.Imagery.Domain.History;

/// <summary>How finished work was done.</summary>
/// <param name="Works">The works, the newest first; those behind one file begin with the one that made it.</param>
public sealed record HistoryList(IReadOnlyList<PastWork> Works);
