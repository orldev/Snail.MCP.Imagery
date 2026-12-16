using Snail.Sdk.Mcp.Hosting.Jobs;

namespace Snail.MCP.Imagery.Application;

/// <summary>Where work of the Imagery server stands, told as the progress of its job.</summary>
/// <typeparam name="TReport">What the server says of it.</typeparam>
/// <param name="progress">The progress of the job.</param>
/// <param name="stageOf">The stage a report stands for; null for one there is nothing to say about.</param>
internal sealed class WorkProgress<TReport>(IProgress<JobProgress> progress, Func<TReport, JobProgress?> stageOf) : IProgress<TReport>
{
    /// <inheritdoc/>
    public void Report(TReport value)
    {
        if (stageOf(value) is { } stage)
            progress.Report(stage);
    }
}
