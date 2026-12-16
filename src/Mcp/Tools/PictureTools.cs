using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Pictures;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Drawing pictures on the Imagery server and saving them on this machine.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
[McpServerToolType]
public sealed class PictureTools(Jobs jobs, IImageryClient? imagery = null)
{
    /// <summary>The kind of job drawing is, in its resource job://imagery/generate/&lt;id&gt;.</summary>
    public const string GenerateKind = "generate";

    /// <summary>What a drawing passes through: it waits, it is drawn, it is saved.</summary>
    private const double Stages = 3;

    /// <summary>Draws pictures and saves them, as a job.</summary>
    [McpServerTool(Name = "imagery_generate", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description(ToolDescriptions.Generate)]
    public async Task<CallToolResult> GenerateAsync(
        [Description(ToolDescriptions.Prompt)] string prompt,
        [Description(ToolDescriptions.File)] string file,
        [Description(ToolDescriptions.Width)] int width = DrawingLimits.UsualSide,
        [Description(ToolDescriptions.Height)] int height = DrawingLimits.UsualSide,
        [Description(ToolDescriptions.Count)] int count = 1,
        [Description(ToolDescriptions.Seeds)] IReadOnlyList<int>? seeds = null,
        [Description(ToolDescriptions.Steps)] int? steps = null,
        [Description(ToolDescriptions.Model)] string? model = null,
        [Description(ToolDescriptions.Urgency)] Urgency urgency = Urgency.High,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default)
    {
        if (imagery is null)
            return ToolAnswer.Failed(ImageryFailures.NotConfigured.As<Generated>());

        if (ProblemOf(file, count, seeds, wait) is { } problem)
            return ToolAnswer.Failed(problem.As<Generated>());

        DrawingRequest request = new()
        {
            Prompt = prompt,
            Model = string.IsNullOrWhiteSpace(model) ? null : model,
            Width = width,
            Height = height,
            Seeds = seeds is { Count: > 0 } ? seeds : Picked(count),
            Steps = steps,
            Urgency = urgency
        };
        List<byte[]> previews = [];
        Job job = jobs.Start(GenerateKind, (progress, token) => DrawAsync(imagery, request, file, previews, progress, token), ImageryToolJson.Default.Generated);
        JobReport report = await job.ForAsync(TimeSpan.FromSeconds(wait), cancellationToken);
        CallToolResult answer = JobAnswer.Envelope(report);

        return report.State == JobState.Succeeded
            ? previews.Aggregate(answer, (shown, preview) => shown.WithImage(preview, "image/jpeg"))
            : answer;
    }

    private static async Task<Answer<Generated>> DrawAsync(
        IImageryClient imagery,
        DrawingRequest request,
        string file,
        List<byte[]> previews,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        try
        {
            DrawingReport report = await imagery.Drawings.DrawAsync(request, new Told(progress), cancellationToken);

            if (report.Failure is { } failure)
                return ImageryFailures.Of(failure);

            progress.Report(new JobProgress(2, Stages, "saving"));
            List<SavedPicture> saved = [];

            foreach (DrawnPicture picture in report.Pictures)
            {
                saved.Add(await SavedAsync(imagery, report.Id, picture, file, cancellationToken));
                previews.Add(await BytesAsync(imagery, report.Id, picture.Number, PictureForm.Preview, cancellationToken));
            }

            await ServerCopies.DropAsync(token => imagery.Drawings.TryRemoveAsync(report.Id, token), cancellationToken);
            double seconds = ServerCopies.SecondsBetween(report.StartedAt, report.EndedAt);

            return Answer.Ok(new Generated(saved, report.Model, report.Steps, report.Engine, seconds));
        }
        catch (Exception failure) when (ImageryFailures.IsOf(failure, cancellationToken))
        {
            return ImageryFailures.Of(failure);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return Answer.Failed($"The pictures are drawn and cannot be saved: {failure.Message}", "Name a file in a folder this machine can write to and draw again with the same seeds.", "notSaved");
        }
    }

    private static async Task<SavedPicture> SavedAsync(IImageryClient imagery, Guid drawing, DrawnPicture picture, string file, CancellationToken cancellationToken)
    {
        byte[] bytes = await BytesAsync(imagery, drawing, picture.Number, PictureForm.Original, cancellationToken);
        string written = await PictureFile.WriteAsync(file, bytes, cancellationToken);

        return new SavedPicture(written, picture.Seed, picture.Width, picture.Height);
    }

    private static async Task<byte[]> BytesAsync(IImageryClient imagery, Guid drawing, int number, PictureForm form, CancellationToken cancellationToken) =>
        await imagery.Drawings.ReadPictureAsync(drawing, number, form, cancellationToken)
        ?? throw new IOException($"the server no longer has picture {number} of the drawing {drawing}");

    /// <remarks>What the server checks is left to the server; here is only what it never hears of.</remarks>
    private static AnswerFailure? ProblemOf(string file, int count, IReadOnlyList<int>? seeds, int wait)
    {
        if (ToolArguments.ProblemOfFile(file) is { } misnamed)
            return misnamed;

        if (count is < 1 or > DrawingLimits.MostSeeds)
            return ToolArguments.Failed($"count is {count}; it is from 1 to {DrawingLimits.MostSeeds}.", "Draw the rest with another call.");

        if (seeds is { Count: > 0 } && count != 1 && count != seeds.Count)
            return ToolArguments.Failed($"count is {count} and there are {seeds.Count} seeds; every seed draws one picture.", "Send the seeds without count, or count without seeds.");

        return ToolArguments.ProblemOfWait(wait) ?? ToolArguments.ProblemOfFolder(file);
    }

    private static List<int> Picked(int count)
    {
        HashSet<int> seeds = [];

        while (seeds.Count < count)
            seeds.Add(Random.Shared.Next());

        return [.. seeds];
    }

    /// <summary>Where a drawing stands, told as the progress of its job.</summary>
    private sealed class Told(IProgress<JobProgress> progress) : IProgress<DrawingReport>
    {
        public void Report(DrawingReport value)
        {
            if (value.State == DrawingState.Waiting)
                progress.Report(new JobProgress(0, Stages, $"waiting, {value.Ahead} ahead"));
            else if (value.State == DrawingState.Drawing)
                progress.Report(new JobProgress(1, Stages, "drawing"));
        }
    }
}
