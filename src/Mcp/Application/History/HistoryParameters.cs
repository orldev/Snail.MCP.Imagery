using Snail.Toolkit.Imagery.History;

namespace Snail.MCP.Imagery.Application.History;

/// <summary>Finished work somebody looks for; the newest of all when nothing is set.</summary>
public sealed record HistoryParameters
{
    /// <summary>The most works of one answer.</summary>
    public const int MaxFound = 100;

    /// <summary>The works of one answer when the call names no number.</summary>
    public const int DefaultFound = 20;

    /// <summary>Words of the prompt or of the names of files.</summary>
    public string? Words { get; init; }

    /// <summary>A picture of this machine that is asked about; it goes with nothing else.</summary>
    public string? File { get; init; }

    /// <summary>What was done; anything when it is left out.</summary>
    public WorkKind? Kind { get; init; }

    /// <summary>The first day, as this machine counts days.</summary>
    public DateOnly? Since { get; init; }

    /// <summary>The last day, which is searched too.</summary>
    public DateOnly? Until { get; init; }

    /// <summary>How many to answer with.</summary>
    public int Most { get; init; } = DefaultFound;
}
