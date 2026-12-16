using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Pictures;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Making pictures of this machine larger on the Imagery server.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
[McpServerToolType]
public sealed class EnlargementTools(Jobs jobs, IImageryClient? imagery = null)
{
    /// <summary>The kind of job enlarging is, in its resource job://imagery/enlarge/&lt;id&gt;.</summary>
    public const string EnlargeKind = "enlarge";

    /// <summary>What an enlargement passes through: it waits, it is enlarged, it is saved.</summary>
    private const double Stages = 3;

    /// <summary>Makes a picture larger and saves it, as a job.</summary>
    [McpServerTool(Name = "imagery_enlarge", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description(ToolDescriptions.Enlarge)]
    public async Task<CallToolResult> EnlargeAsync(
        [Description(ToolDescriptions.EnlargedPicture)] string picture,
        [Description(ToolDescriptions.EnlargedFile)] string file,
        [Description(ToolDescriptions.Scale)] int scale = EnlargementLimits.LeastScale,
        [Description(ToolDescriptions.EnlargingModel)] string? model = null,
        [Description(ToolDescriptions.Urgency)] Urgency urgency = Urgency.Normal,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default)
    {
        if (imagery is null)
            return ToolAnswer.Failed(ImageryFailures.NotConfigured.As<EnlargedPicture>());

        AnswerFailure? problem = ToolArguments.ProblemOfPicture("picture", picture)
            ?? ToolArguments.ProblemOfFile(file)
            ?? ToolArguments.ProblemOfWait(wait)
            ?? ToolArguments.ProblemOfFolder(file);

        if (problem is not null)
            return ToolAnswer.Failed(problem.As<EnlargedPicture>());

        EnlargementRequest request = new()
        {
            Scale = scale,
            Model = string.IsNullOrWhiteSpace(model) ? null : model,
            Urgency = urgency
        };
        List<byte[]> previews = [];
        Job job = jobs.Start(EnlargeKind, (progress, token) => EnlargeAsync(imagery, request, picture, file, previews, progress, token), ImageryToolJson.Default.EnlargedPicture);

        return await PictureAnswer.OfAsync(job, previews, wait, cancellationToken);
    }

    private static async Task<Answer<EnlargedPicture>> EnlargeAsync(
        IImageryClient imagery,
        EnlargementRequest request,
        string picture,
        string file,
        List<byte[]> previews,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        try
        {
            byte[] small = await File.ReadAllBytesAsync(picture, cancellationToken);
            EnlargementReport report = await imagery.Enlargements.EnlargeAsync(small, request, new Told(progress), cancellationToken);

            if (report.Failure is { } failure)
                return ImageryFailures.Of(failure);

            progress.Report(new JobProgress(2, Stages, "saving"));
            byte[] large = await BytesAsync(imagery, report.Id, PictureForm.Original, cancellationToken);
            string written = await NewFile.WriteAsync(file, large, cancellationToken);
            previews.Add(await BytesAsync(imagery, report.Id, PictureForm.Preview, cancellationToken));
            await ServerCopies.DropAsync(token => imagery.Enlargements.TryRemoveAsync(report.Id, token), cancellationToken);
            double seconds = ServerCopies.SecondsBetween(report.StartedAt, report.EndedAt);

            return Answer.Ok(new EnlargedPicture(written, report.Width, report.Height, report.Model, report.Engine, seconds));
        }
        catch (Exception failure) when (ImageryFailures.IsOf(failure, cancellationToken))
        {
            return ImageryFailures.Of(failure);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return Answer.Failed($"The picture cannot be read or the larger one cannot be saved: {failure.Message}", "Name a picture this machine can read and a file in a folder it can write to.", "notSaved");
        }
    }

    private static async Task<byte[]> BytesAsync(IImageryClient imagery, Guid enlargement, PictureForm form, CancellationToken cancellationToken) =>
        await imagery.Enlargements.ReadPictureAsync(enlargement, form, cancellationToken)
        ?? throw new IOException($"the server no longer has the picture of the enlargement {enlargement}");

    /// <summary>Where an enlargement stands, told as the progress of its job.</summary>
    private sealed class Told(IProgress<JobProgress> progress) : IProgress<EnlargementReport>
    {
        public void Report(EnlargementReport value)
        {
            if (value.State == EnlargementState.Waiting)
                progress.Report(new JobProgress(0, Stages, LineWords.Of(value.Ahead)));
            else if (value.State == EnlargementState.Enlarging)
                progress.Report(new JobProgress(1, Stages, "enlarging"));
        }
    }
}
