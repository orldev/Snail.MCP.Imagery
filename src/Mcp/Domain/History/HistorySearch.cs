using Snail.Toolkit.Imagery.History;

namespace Snail.MCP.Imagery.Domain.History;

/// <summary>Which work of the history is looked for.</summary>
/// <param name="Words">Words the prompt or the name of a file has to contain, each of them in any place and any case; any work when there are none.</param>
/// <param name="Kind">What was done; anything when null.</param>
/// <param name="Since">The earliest moment of finishing.</param>
/// <param name="Until">The moment all of it has to be before.</param>
/// <param name="Most">The most works to find.</param>
public sealed record HistorySearch(IReadOnlyList<string> Words, WorkKind? Kind, DateTimeOffset Since, DateTimeOffset Until, int Most)
{
    /// <summary>All the work of a kind.</summary>
    public static HistorySearch AllOf(WorkKind kind) => new([], kind, DateTimeOffset.MinValue, DateTimeOffset.MaxValue, int.MaxValue);

    /// <summary>Whether the work is one of those looked for.</summary>
    public bool IsFor(PastWork work) =>
        (Kind is null || work.Entry.Kind == Kind)
        && work.Entry.EndedAt >= Since
        && work.Entry.EndedAt < Until
        && Words.All(word => IsIn(work, word));

    private static bool IsIn(PastWork work, string word) =>
        work.Entry.Prompt?.Contains(word, StringComparison.OrdinalIgnoreCase) is true
        || work.Sources.Concat(work.Files).Any(file => Path.GetFileName(file.Path).Contains(word, StringComparison.OrdinalIgnoreCase));
}
