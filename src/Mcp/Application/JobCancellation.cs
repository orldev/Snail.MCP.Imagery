using Snail.MCP.Imagery.Configuration;
using Snail.MCP.Imagery.Domain;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;

namespace Snail.MCP.Imagery.Application;

/// <summary>Stops the jobs of this server.</summary>
/// <param name="jobs">Every job of this server, whatever its kind.</param>
public sealed class JobCancellation(Jobs jobs)
{
    private const string Installations = $"job://{ImagerySettings.Name}/{JobKinds.Install}/";

    /// <summary>How long a job is given to end once it is told to: the client takes up to 5 seconds to remove its work from the server.</summary>
    private static readonly TimeSpan Ending = TimeSpan.FromSeconds(10);

    /// <summary>Stops a running job and the work it has at the Imagery server; answers with how it ended.</summary>
    /// <param name="uri">The resource of the job.</param>
    /// <param name="cancellationToken">Stops the waiting for its end.</param>
    public async Task<Answer<StoppedJob>> StopAsync(string uri, CancellationToken cancellationToken)
    {
        if (uri.StartsWith(Installations, StringComparison.Ordinal))
            return Refusals.Arguments("A download belongs to the Imagery server and goes on without its job.", "Stop it with imagery_model_remove and the name of the model.");

        if (jobs.Find(uri) is not { } found)
            return Refusals.NotFound($"There is no job '{uri}'.", "Send the uri a tool of this server answered with; jobs do not outlive the server.");

        if (found.Report.State == JobState.Running)
            found.Cancel();

        JobReport report = await found.ForAsync(Ending, cancellationToken);

        return Answer.Ok(new StoppedJob(report.Uri, ToolAnswer.Word(report.State, WordCase.Camel)));
    }
}
