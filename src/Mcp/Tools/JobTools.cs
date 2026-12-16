using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Application;
using Snail.Sdk.Mcp.Hosting.Answers;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Stopping the jobs of this server.</summary>
/// <param name="cancellation">What stops them.</param>
[McpServerToolType]
public sealed class JobTools(JobCancellation cancellation)
{
    /// <summary>Stops a running job and the work it has at the Imagery server.</summary>
    [McpServerTool(Name = "imagery_cancel", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Cancel)]
    public async Task<CallToolResult> CancelAsync(
        [Description(ToolDescriptions.CancelledJob)] string job,
        CancellationToken cancellationToken = default) =>
        ToolAnswer.From(await cancellation.StopAsync(job, cancellationToken), ImageryToolJson.Default.StoppedJob);
}
