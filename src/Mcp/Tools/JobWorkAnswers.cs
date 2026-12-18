using System.Text.Json.Serialization.Metadata;
using ModelContextProtocol.Protocol;
using Snail.MCP.Imagery.Application;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;

namespace Snail.MCP.Imagery.Tools;

/// <summary>How work that takes time is answered: as a job, with its result when it ends within the wait.</summary>
internal static class JobWorkAnswers
{
    extension(Jobs jobs)
    {
        /// <summary>Begins the work as a job and answers with the job as it stands, or with why it cannot begin.</summary>
        /// <remarks>Once it succeeded, a small copy of each picture it made goes with the answer.</remarks>
        /// <param name="kind">The kind of the job.</param>
        /// <param name="asked">What the job runs, or why it cannot run.</param>
        /// <param name="type">How its result is written.</param>
        /// <param name="wait">How many seconds the caller waits for the end.</param>
        /// <param name="cancellationToken">Stops the waiting and not the job.</param>
        public async Task<CallToolResult> AnswerAsync<T>(string kind, Answer<JobWork<T>> asked, JsonTypeInfo<T> type, int wait, CancellationToken cancellationToken)
        {
            if (!asked.TryGet(out JobWork<T>? work))
                return ToolAnswer.Failed(asked);

            if (wait < 0)
                return ToolAnswer.Failed(Refusals.Arguments($"wait is {wait}; it is 0 seconds or more.", "Send 0 to answer at once, or the seconds to wait.").As<T>());

            JobReport report = await jobs.Start(kind, work.RunAsync, type).ForAsync(TimeSpan.FromSeconds(wait), cancellationToken);
            CallToolResult answer = JobAnswer.Envelope(report);

            return report.State == JobState.Succeeded
                ? work.Previews.Aggregate(answer, (shown, preview) => shown.WithImage(preview, "image/jpeg"))
                : answer;
        }
    }
}
