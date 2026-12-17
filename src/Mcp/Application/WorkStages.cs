using Snail.Sdk.Mcp.Hosting.Jobs;

namespace Snail.MCP.Imagery.Application;

/// <summary>What work of the Imagery server passes through, as the progress of its job: it waits, it is done, its files are saved.</summary>
internal static class WorkStages
{
    private const double All = 3;

    /// <summary>The server is done, and its files are on their way here.</summary>
    public static JobProgress Saving { get; } = new(2, All, "saving");

    /// <summary>The work stands in the queue.</summary>
    /// <remarks>A work nothing stands before may have begun already: the server is silent until what it was asked about changes, for up to 50 seconds.</remarks>
    /// <param name="ahead">How many works come before it.</param>
    public static JobProgress Waiting(int ahead) => new(0, All, ahead == 0 ? "first in the queue, about to begin" : $"waiting, {ahead} ahead");

    /// <summary>The work is being done.</summary>
    /// <param name="what">What the server does: drawing, cutting, enlarging.</param>
    public static JobProgress Doing(string what) => new(1, All, what);
}
