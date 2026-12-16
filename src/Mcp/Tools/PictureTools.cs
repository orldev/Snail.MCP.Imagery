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

    /// <summary>The kind of job drawing from photos is, in its resource job://imagery/edit/&lt;id&gt;.</summary>
    public const string EditKind = "edit";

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
        [Description(ToolDescriptions.Urgency)] Urgency urgency = Urgency.Normal,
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
        Drawing drawing = new((told, token) => imagery.Drawings.DrawAsync(request, told, token), file);

        return await AnswerAsync(imagery, GenerateKind, drawing, wait, cancellationToken);
    }

    /// <summary>Draws pictures from photos and words about them and saves them, as a job.</summary>
    [McpServerTool(Name = "imagery_edit", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description(ToolDescriptions.Edit)]
    public async Task<CallToolResult> EditAsync(
        [Description(ToolDescriptions.EditPrompt)] string prompt,
        [Description(ToolDescriptions.Photos)] IReadOnlyList<string> photos,
        [Description(ToolDescriptions.EditedFile)] string file,
        [Description(ToolDescriptions.EditedWidth)] int? width = null,
        [Description(ToolDescriptions.EditedHeight)] int? height = null,
        [Description(ToolDescriptions.Count)] int count = 1,
        [Description(ToolDescriptions.EditSeeds)] IReadOnlyList<int>? seeds = null,
        [Description(ToolDescriptions.Steps)] int? steps = null,
        [Description(ToolDescriptions.EditingModel)] string? model = null,
        [Description(ToolDescriptions.Urgency)] Urgency urgency = Urgency.Normal,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default)
    {
        if (imagery is null)
            return ToolAnswer.Failed(ImageryFailures.NotConfigured.As<Generated>());

        if ((ProblemOf(photos) ?? ProblemOf(file, count, seeds, wait)) is { } problem)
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
        Answer<IReadOnlyList<ReadOnlyMemory<byte>>> read = await ReadAsync(photos, cancellationToken);

        if (!read.TryGet(out IReadOnlyList<ReadOnlyMemory<byte>>? sent))
            return ToolAnswer.Failed(read);

        Drawing drawing = new((told, token) => imagery.Drawings.EditAsync(sent, request, told, token), file);

        return await AnswerAsync(imagery, EditKind, drawing, wait, cancellationToken);
    }

    private async Task<CallToolResult> AnswerAsync(IImageryClient imagery, string kind, Drawing drawing, int wait, CancellationToken cancellationToken)
    {
        List<byte[]> previews = [];
        Job job = jobs.Start(kind, (progress, token) => DrawAsync(imagery, drawing, previews, progress, token), ImageryToolJson.Default.Generated);

        return await PictureAnswer.OfAsync(job, previews, wait, cancellationToken);
    }

    private static async Task<Answer<IReadOnlyList<ReadOnlyMemory<byte>>>> ReadAsync(IReadOnlyList<string> photos, CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<byte>> read = [];

        try
        {
            foreach (string photo in photos)
                read.Add(await File.ReadAllBytesAsync(photo, cancellationToken));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return ToolArguments.Failed($"A photo cannot be read: {failure.Message}", "Name photos this machine can read.");
        }

        return Answer.Ok<IReadOnlyList<ReadOnlyMemory<byte>>>(read);
    }

    private static async Task<Answer<Generated>> DrawAsync(
        IImageryClient imagery,
        Drawing drawing,
        List<byte[]> previews,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        try
        {
            DrawingReport report = await drawing.DrawAsync(new Told(progress), cancellationToken);

            if (report.Failure is { } failure)
                return ImageryFailures.Of(failure);

            progress.Report(new JobProgress(2, Stages, "saving"));
            List<SavedPicture> saved = [];

            foreach (DrawnPicture picture in report.Pictures)
            {
                saved.Add(await SavedAsync(imagery, report.Id, picture, drawing.File, cancellationToken));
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
        string written = await NewFile.WriteAsync(file, bytes, cancellationToken);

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

    private static AnswerFailure? ProblemOf(IReadOnlyList<string> photos) =>
        photos.Count is < 1 or > DrawingLimits.MostPhotos
            ? ToolArguments.Failed($"There are {photos.Count} photos; a picture is drawn from 1 to {DrawingLimits.MostPhotos}.", "Send the photos it needs; imagery_generate draws from words alone.")
            : photos.Select(photo => ToolArguments.ProblemOfPicture("A photo", photo)).FirstOrDefault(problem => problem is not null);

    private static List<int> Picked(int count)
    {
        HashSet<int> seeds = [];

        while (seeds.Count < count)
            seeds.Add(Random.Shared.Next());

        return [.. seeds];
    }

    /// <summary>A drawing to ask the server for.</summary>
    /// <param name="DrawAsync">Has it drawn, from words or from photos.</param>
    /// <param name="File">Where the first picture goes.</param>
    private sealed record Drawing(Func<IProgress<DrawingReport>, CancellationToken, Task<DrawingReport>> DrawAsync, string File);

    /// <summary>Where a drawing stands, told as the progress of its job.</summary>
    private sealed class Told(IProgress<JobProgress> progress) : IProgress<DrawingReport>
    {
        public void Report(DrawingReport value)
        {
            if (value.State == DrawingState.Waiting)
                progress.Report(new JobProgress(0, Stages, LineWords.Of(value.Ahead)));
            else if (value.State == DrawingState.Drawing)
                progress.Report(new JobProgress(1, Stages, "drawing"));
        }
    }
}
