using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Configuration;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Stopping the jobs of this server.</summary>
/// <param name="jobs">The jobs of this server.</param>
[McpServerToolType]
public sealed class JobTools(Jobs jobs)
{
    private const string Installations = $"job://{ImagerySettings.Name}/{ModelTools.InstallKind}/";

    /// <summary>How long a job is given to end once it is told to: the client takes up to 5 seconds to remove its work from the server.</summary>
    private static readonly TimeSpan Ending = TimeSpan.FromSeconds(10);

    /// <summary>Stops a running job and the work it has at the Imagery server.</summary>
    [McpServerTool(Name = "imagery_cancel", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Cancel)]
    public async Task<CallToolResult> CancelAsync(
        [Description(ToolDescriptions.CancelledJob)] string job,
        CancellationToken cancellationToken = default)
    {
        if (job.StartsWith(Installations, StringComparison.Ordinal))
            return ToolAnswer.Failed(ToolArguments.Failed("A download belongs to the Imagery server and goes on without its job.", "Stop it with imagery_model_remove and the name of the model.").As<StoppedJob>());

        if (jobs.Find(job) is not { } found)
            return ToolAnswer.Failed(Answer.Failed($"There is no job '{job}'.", "Send the uri a tool of this server answered with; jobs do not outlive the server.", RefusalTypes.NotFound).As<StoppedJob>());

        if (found.Report.State == JobState.Running)
            found.Cancel();

        JobReport report = await found.ForAsync(Ending, cancellationToken);

        StoppedJob stopped = new(report.Uri, ToolAnswer.Word(report.State, WordCase.Camel));

        return ToolAnswer.Ok(stopped, ImageryToolJson.Default.StoppedJob);
    }
}
