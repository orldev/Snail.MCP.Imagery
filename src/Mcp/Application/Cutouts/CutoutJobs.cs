using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain;
using Snail.MCP.Imagery.Domain.Cutouts;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.MCP.Imagery.Application.Cutouts;

/// <summary>Cuts things out of pictures of this machine on the Imagery server.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="history">Told which file a cutout began with and which it was saved as.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class CutoutJobs(ILocalFiles files, IWorkHistory history, IImageryClient? imagery = null)
{
    /// <summary>The cutting, or what is wrong with its parameters.</summary>
    public Answer<JobWork<CutoutResult>> Of(CutoutParameters parameters)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if ((files.ProblemOfPicture("picture", parameters.Picture) ?? files.ProblemOfPlace(parameters.File, PictureFile.Extension)) is { } problem)
            return problem;

        List<ReadOnlyMemory<byte>> previews = [];
        JobWork<CutoutResult> work = new((progress, token) => CutOutAsync(imagery, parameters, previews, progress, token)) { Previews = previews };

        return Answer.Ok(work);
    }

    private async Task<Answer<CutoutResult>> CutOutAsync(
        IImageryClient server,
        CutoutParameters parameters,
        List<ReadOnlyMemory<byte>> previews,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        List<SavedCutout> saved = [];

        try
        {
            Answer<ReadOnlyMemory<byte>> read = await files.ReadAsync(parameters.Picture, cancellationToken);

            if (!read.TryGet(out ReadOnlyMemory<byte> picture))
                return read.As<CutoutResult>();

            CutoutReport report = await server.Cutouts.CutOutAsync(picture, parameters.ToRequest(), new WorkProgress<CutoutReport>(progress, StageOf), cancellationToken);

            if (report.Failure is { } failure)
                return Refusals.Of(failure);

            history.AddSources(report.Id, [WorkFile.Of(1, parameters.Picture, picture.Span)]);
            progress.Report(WorkStages.Saving);

            foreach (Silhouette silhouette in report.Silhouettes)
            {
                if (await SaveAsync(server.Cutouts, report.Id, silhouette, parameters, saved, previews, cancellationToken) is { } unsaved)
                    return Refusals.Beside(unsaved, FilesOf(saved));
            }

            await ServerCleanup.DropAsync(token => server.Cutouts.TryRemoveAsync(report.Id, token), cancellationToken);

            return saved.Count == 0 ? NothingFound(parameters) : Answer.Ok(Removed(report, parameters, saved));
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Beside(Refusals.Of(failure), FilesOf(saved));
        }
    }

    /// <summary>Brings one thing, its small copy and its mask here; null when they are saved, or why they are not.</summary>
    private async Task<AnswerFailure?> SaveAsync(
        ICutouts cutouts,
        Guid cutout,
        Silhouette silhouette,
        CutoutParameters parameters,
        List<SavedCutout> saved,
        List<ReadOnlyMemory<byte>> previews,
        CancellationToken cancellationToken)
    {
        byte[]? preview = await cutouts.ReadSilhouetteAsync(cutout, silhouette.Number, SilhouetteVariant.Preview, cancellationToken);
        byte[]? thing = await cutouts.ReadSilhouetteAsync(cutout, silhouette.Number, SilhouetteVariant.Cutout, cancellationToken);
        byte[]? grey = parameters.IsMasked ? await cutouts.ReadSilhouetteAsync(cutout, silhouette.Number, SilhouetteVariant.Mask, cancellationToken) : null;

        if (preview is null || thing is null || (parameters.IsMasked && grey is null))
            return Refusals.Vanished($"silhouette {silhouette.Number} of the cutout {cutout}");

        Answer<string> written = await files.SaveAsync(parameters.File, thing, cancellationToken);

        if (!written.TryGet(out string? place))
            return Unsaved(written);

        int? box = parameters.Boxes.Count > 0 ? silhouette.Number : null;
        saved.Add(new SavedCutout(place, null, box, silhouette.Coverage, silhouette.Confidence));
        previews.Add(preview);
        history.AddFile(cutout, WorkFile.Of(silhouette.Number, place, thing));

        if (grey is null)
            return null;

        Answer<string> masked = await files.SaveAsync(PictureFile.MaskOf(place), grey, cancellationToken);

        if (!masked.TryGet(out string? mask))
            return Unsaved(masked);

        saved[^1] = saved[^1] with { Mask = mask };
        history.AddFile(cutout, WorkFile.Of(silhouette.Number, mask, grey));

        return null;
    }

    private static CutoutResult Removed(CutoutReport report, CutoutParameters parameters, IReadOnlyList<SavedCutout> saved)
    {
        IEnumerable<int> asked = Enumerable.Range(1, parameters.Boxes.Count);
        IReadOnlyList<int> empty = [.. asked.Except(report.Silhouettes.Select(silhouette => silhouette.Number))];
        double seconds = ServerCleanup.SecondsBetween(report.StartedAt, report.EndedAt);

        return new CutoutResult(saved, empty, report.Width, report.Height, report.Model, report.Engine, seconds);
    }

    private static IEnumerable<string> FilesOf(IReadOnlyList<SavedCutout> saved) =>
        saved.SelectMany(cutout => new[] { cutout.File, cutout.Mask }).OfType<string>();

    private static AnswerFailure Unsaved(Answer<string> written) =>
        Refusals.Unsaved($"What was cut out cannot be saved: {written.Error}", "Name a file in a folder this machine can write to.");

    private static AnswerFailure NothingFound(CutoutParameters parameters) =>
        parameters.Boxes.Count > 0
            ? Refusals.Nothing("Nothing stands out in any of the boxes.", "Look at the picture and draw each box close around its thing: shares of the width and height from 0 to 1.")
            : Refusals.Nothing("Nothing in the picture stands out as its subject.", "Say where the thing is with a box around it in boxes.");

    private static JobProgress? StageOf(CutoutReport report) => report.State switch
    {
        CutoutState.Waiting => WorkStages.Waiting(report.QueuedAhead),
        CutoutState.Cutting => WorkStages.Doing("cutting"),
        _ => null
    };
}
