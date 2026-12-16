using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Pictures;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Cutting things out of pictures of this machine on the Imagery server.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
[McpServerToolType]
public sealed class CutoutTools(Jobs jobs, IImageryClient? imagery = null)
{
    /// <summary>The kind of job cutting is, in its resource job://imagery/cutout/&lt;id&gt;.</summary>
    public const string CutoutKind = "cutout";

    /// <summary>What a cutout passes through: it waits, it is cut, it is saved.</summary>
    private const double Stages = 3;

    /// <summary>Cuts the subject or the things in boxes out of a picture and saves them, as a job.</summary>
    [McpServerTool(Name = "imagery_remove_background", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description(ToolDescriptions.RemoveBackground)]
    public async Task<CallToolResult> RemoveBackgroundAsync(
        [Description(ToolDescriptions.Picture)] string picture,
        [Description(ToolDescriptions.CutoutFile)] string file,
        [Description(ToolDescriptions.Boxes)] IReadOnlyList<PictureBox>? boxes = null,
        [Description(ToolDescriptions.WithMask)] bool withMask = false,
        [Description(ToolDescriptions.CutoutModel)] string? model = null,
        [Description(ToolDescriptions.Urgency)] Urgency urgency = Urgency.High,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default)
    {
        if (imagery is null)
            return ToolAnswer.Failed(ImageryFailures.NotConfigured.As<BackgroundRemoval>());

        if ((ProblemOfPicture(picture) ?? ToolArguments.ProblemOfFile(file) ?? ToolArguments.ProblemOfWait(wait) ?? ToolArguments.ProblemOfFolder(file)) is { } problem)
            return ToolAnswer.Failed(problem.As<BackgroundRemoval>());

        CutoutRequest request = new()
        {
            Boxes = boxes ?? [],
            Model = string.IsNullOrWhiteSpace(model) ? null : model,
            Urgency = urgency
        };
        CutoutPlace place = new(picture, file, withMask);
        List<byte[]> previews = [];
        Job job = jobs.Start(CutoutKind, (progress, token) => CutOutAsync(imagery, request, place, previews, progress, token), ImageryToolJson.Default.BackgroundRemoval);
        JobReport report = await job.ForAsync(TimeSpan.FromSeconds(wait), cancellationToken);
        CallToolResult answer = JobAnswer.Envelope(report);

        return report.State == JobState.Succeeded
            ? previews.Aggregate(answer, (shown, preview) => shown.WithImage(preview, "image/jpeg"))
            : answer;
    }

    private static async Task<Answer<BackgroundRemoval>> CutOutAsync(
        IImageryClient imagery,
        CutoutRequest request,
        CutoutPlace place,
        List<byte[]> previews,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        try
        {
            byte[] picture = await File.ReadAllBytesAsync(place.Picture, cancellationToken);
            CutoutReport report = await imagery.Cutouts.CutOutAsync(picture, request, new Told(progress), cancellationToken);

            if (report.Failure is { } failure)
                return ImageryFailures.Of(failure);

            progress.Report(new JobProgress(2, Stages, "saving"));
            List<SavedCutout> saved = [];

            foreach (Silhouette silhouette in report.Silhouettes)
            {
                saved.Add(await SavedAsync(imagery, report.Id, silhouette, place, request.Boxes.Count > 0, cancellationToken));
                previews.Add(await BytesAsync(imagery, report.Id, silhouette.Number, SilhouetteForm.Preview, cancellationToken));
            }

            await ServerCopies.DropAsync(token => imagery.Cutouts.TryRemoveAsync(report.Id, token), cancellationToken);

            return saved.Count == 0 ? NothingFound(request) : Answer.Ok(Removed(report, request, saved));
        }
        catch (Exception failure) when (ImageryFailures.IsOf(failure, cancellationToken))
        {
            return ImageryFailures.Of(failure);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return Answer.Failed($"The picture cannot be read or what was cut out of it cannot be saved: {failure.Message}", "Name a picture this machine can read and a file in a folder it can write to.", "notSaved");
        }
    }

    private static BackgroundRemoval Removed(CutoutReport report, CutoutRequest request, IReadOnlyList<SavedCutout> saved)
    {
        IEnumerable<int> asked = Enumerable.Range(1, request.Boxes.Count);
        IReadOnlyList<int> empty = [.. asked.Except(report.Silhouettes.Select(silhouette => silhouette.Number))];
        double seconds = ServerCopies.SecondsBetween(report.StartedAt, report.EndedAt);

        return new BackgroundRemoval(saved, empty, report.Width, report.Height, report.Model, report.Engine, seconds);
    }

    /// <remarks>No file was written, so it is a failure: a caller that goes on to use the file must not take this for a success.</remarks>
    private static AnswerFailure NothingFound(CutoutRequest request) =>
        request.Boxes.Count > 0
            ? Answer.Failed("Nothing stands out in any of the boxes.", "Look at the picture and draw each box close around its thing: shares of the width and height from 0 to 1.", "nothingFound")
            : Answer.Failed("Nothing in the picture stands out as its subject.", "Say where the thing is with a box around it in boxes.", "nothingFound");

    private static async Task<SavedCutout> SavedAsync(IImageryClient imagery, Guid cutout, Silhouette silhouette, CutoutPlace place, bool hasBoxes, CancellationToken cancellationToken)
    {
        byte[] bytes = await BytesAsync(imagery, cutout, silhouette.Number, SilhouetteForm.Cutout, cancellationToken);
        string written = await PictureFile.WriteAsync(place.File, bytes, cancellationToken);
        string? mask = null;

        if (place.IsMasked)
        {
            byte[] grey = await BytesAsync(imagery, cutout, silhouette.Number, SilhouetteForm.Mask, cancellationToken);
            mask = await PictureFile.WriteAsync(PictureFile.MaskOf(written), grey, cancellationToken);
        }

        return new SavedCutout(written, mask, hasBoxes ? silhouette.Number : null, silhouette.Coverage, silhouette.Sureness);
    }

    private static async Task<byte[]> BytesAsync(IImageryClient imagery, Guid cutout, int number, SilhouetteForm form, CancellationToken cancellationToken) =>
        await imagery.Cutouts.ReadSilhouetteAsync(cutout, number, form, cancellationToken)
        ?? throw new IOException($"the server no longer has silhouette {number} of the cutout {cutout}");

    private static AnswerFailure? ProblemOfPicture(string picture)
    {
        if (!Path.IsPathFullyQualified(picture) || !File.Exists(picture))
            return ToolArguments.Failed($"picture is '{picture}'; it is the absolute path of a file on this machine.", "Send the path of a PNG, JPEG or WebP file that is there.");

        long bytes = new FileInfo(picture).Length;

        return bytes > ImageryLimits.MostPictureBytes
            ? ToolArguments.Failed($"The picture takes {bytes} bytes; the most is {ImageryLimits.MostPictureBytes}.", "Save it smaller or as a JPEG and send that.")
            : null;
    }

    /// <summary>The files of one call.</summary>
    /// <param name="Picture">The picture to cut from.</param>
    /// <param name="File">Where the first thing cut out goes.</param>
    /// <param name="IsMasked">Whether a mask goes beside each.</param>
    private sealed record CutoutPlace(string Picture, string File, bool IsMasked);

    /// <summary>Where a cutout stands, told as the progress of its job.</summary>
    private sealed class Told(IProgress<JobProgress> progress) : IProgress<CutoutReport>
    {
        public void Report(CutoutReport value)
        {
            if (value.State == CutoutState.Waiting)
                progress.Report(new JobProgress(0, Stages, $"waiting, {value.Ahead} ahead"));
            else if (value.State == CutoutState.Cutting)
                progress.Report(new JobProgress(1, Stages, "cutting"));
        }
    }
}
