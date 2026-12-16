using ModelContextProtocol.Protocol;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;

namespace Snail.MCP.Imagery.Tools;

/// <summary>The answer of a tool whose job makes pictures.</summary>
internal static class PictureAnswer
{
    /// <summary>The job as it stands, with a small copy of each picture once it succeeded.</summary>
    /// <param name="job">The job.</param>
    /// <param name="previews">The small copies, which the job fills before it ends.</param>
    /// <param name="wait">How many seconds the caller waits for the end.</param>
    /// <param name="cancellationToken">Stops the waiting and not the job.</param>
    public static async Task<CallToolResult> OfAsync(Job job, IReadOnlyList<byte[]> previews, int wait, CancellationToken cancellationToken)
    {
        JobReport report = await job.ForAsync(TimeSpan.FromSeconds(wait), cancellationToken);
        CallToolResult answer = JobAnswer.Envelope(report);

        return report.State == JobState.Succeeded
            ? previews.Aggregate(answer, (shown, preview) => shown.WithImage(preview, "image/jpeg"))
            : answer;
    }
}
