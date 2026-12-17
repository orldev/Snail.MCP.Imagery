using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain;
using Snail.MCP.Imagery.Domain.Drawings;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.MCP.Imagery.Application.Drawings;

/// <summary>Draws pictures on the Imagery server and saves them on this machine.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="history">Told which files a drawing began with and was saved as.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class DrawingJobs(ILocalFiles files, IWorkHistory history, IImageryClient? imagery = null)
{
    /// <summary>The drawing from words alone, or what is wrong with its parameters.</summary>
    public Answer<JobWork<DrawingResult>> FromWords(DrawingParameters parameters)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if (ProblemOf(parameters) is { } problem)
            return problem;

        DrawingRequest request = parameters.ToRequest();

        return Answer.Ok(Drawing(imagery, parameters, async (told, token) => Answer.Ok(await imagery.Drawings.DrawAsync(request, told, token))));
    }

    /// <summary>The drawing from photos and words about them, or what is wrong with its parameters.</summary>
    public Answer<JobWork<DrawingResult>> FromPhotos(IReadOnlyList<string> photos, DrawingParameters parameters)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if ((ProblemOf(photos) ?? ProblemOf(parameters)) is { } problem)
            return problem;

        return Answer.Ok(Drawing(imagery, parameters, (told, token) => EditAsync(imagery, photos, parameters.ToRequest(), told, token)));
    }

    private JobWork<DrawingResult> Drawing(IImageryClient server, DrawingParameters parameters, Func<IProgress<DrawingReport>, CancellationToken, Task<Answer<DrawingReport>>> drawAsync)
    {
        List<ReadOnlyMemory<byte>> previews = [];

        return new JobWork<DrawingResult>((progress, token) => DrawAsync(server, parameters.File, previews, drawAsync, progress, token)) { Previews = previews };
    }

    private async Task<Answer<DrawingReport>> EditAsync(
        IImageryClient server,
        IReadOnlyList<string> photos,
        DrawingRequest request,
        IProgress<DrawingReport> told,
        CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<byte>> sent = [];
        List<WorkFile> sources = [];

        foreach (string photo in photos)
        {
            Answer<ReadOnlyMemory<byte>> read = await files.ReadAsync(photo, cancellationToken);

            if (!read.TryGet(out ReadOnlyMemory<byte> bytes))
                return read.As<DrawingReport>();

            sent.Add(bytes);
            sources.Add(WorkFile.Of(sent.Count, photo, bytes.Span));
        }

        DrawingReport report = await server.Drawings.EditAsync(sent, request, told, cancellationToken);
        history.AddSources(report.Id, sources);

        return Answer.Ok(report);
    }

    private async Task<Answer<DrawingResult>> DrawAsync(
        IImageryClient server,
        string file,
        List<ReadOnlyMemory<byte>> previews,
        Func<IProgress<DrawingReport>, CancellationToken, Task<Answer<DrawingReport>>> drawAsync,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        List<SavedPicture> saved = [];

        try
        {
            Answer<DrawingReport> drawn = await drawAsync(new WorkProgress<DrawingReport>(progress, StageOf), cancellationToken);

            if (!drawn.TryGet(out DrawingReport? report))
                return drawn.As<DrawingResult>();

            if (report.Failure is { } failure)
                return Refusals.Of(failure);

            progress.Report(WorkStages.Saving);

            foreach (DrawnPicture picture in report.Pictures)
            {
                if (await SaveAsync(server.Drawings, report, picture, file, saved, previews, cancellationToken) is { } unsaved)
                    return Refusals.Beside(unsaved, saved.Select(one => one.File));
            }

            await ServerCleanup.DropAsync(token => server.Drawings.TryRemoveAsync(report.Id, token), cancellationToken);
            double seconds = ServerCleanup.SecondsBetween(report.StartedAt, report.EndedAt);

            return Answer.Ok(new DrawingResult(saved, report.Model, report.Steps, report.Engine, seconds));
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Beside(Refusals.Of(failure), saved.Select(picture => picture.File));
        }
    }

    /// <summary>Brings one picture and its small copy here; null when it is saved, or why it is not.</summary>
    private async Task<AnswerFailure?> SaveAsync(
        IDrawings drawings,
        DrawingReport report,
        DrawnPicture picture,
        string file,
        List<SavedPicture> saved,
        List<ReadOnlyMemory<byte>> previews,
        CancellationToken cancellationToken)
    {
        byte[]? preview = await drawings.ReadPictureAsync(report.Id, picture.Number, PictureVariant.Preview, cancellationToken);
        byte[]? original = await drawings.ReadPictureAsync(report.Id, picture.Number, PictureVariant.Original, cancellationToken);

        if (preview is null || original is null)
            return Refusals.Vanished($"picture {picture.Number} of the drawing {report.Id}");

        Answer<string> written = await files.SaveAsync(file, original, cancellationToken);

        if (!written.TryGet(out string? place))
            return Refusals.Unsaved($"The pictures are drawn and cannot be saved: {written.Error}", HintToSave(report));

        saved.Add(new SavedPicture(place, picture.Seed, picture.Width, picture.Height));
        previews.Add(preview);
        history.AddFile(report.Id, WorkFile.Of(picture.Number, place, original));

        return null;
    }

    private static string HintToSave(DrawingReport report)
    {
        string kept = report.ExpiresAt is { } until ? $" The server keeps them until {until:u} as the drawing {report.Id}." : "";

        return $"Name a file in a folder this machine can write to and draw again with the same seeds.{kept}";
    }

    /// <remarks>What the server checks is left to the server; here is only what it never hears of.</remarks>
    private AnswerFailure? ProblemOf(DrawingParameters parameters)
    {
        if (parameters.Count is < 1 or > DrawingLimits.MaxSeeds)
            return Refusals.Arguments($"count is {parameters.Count}; it is from 1 to {DrawingLimits.MaxSeeds}.", "Draw the rest with another call.");

        if (parameters.Seeds.Count > 0 && parameters.Count != 1 && parameters.Count != parameters.Seeds.Count)
            return Refusals.Arguments($"count is {parameters.Count} and there are {parameters.Seeds.Count} seeds; every seed draws one picture.", "Send the seeds without count, or count without seeds.");

        return files.ProblemOfPlace(parameters.File, PictureFile.Extension);
    }

    private AnswerFailure? ProblemOf(IReadOnlyList<string> photos) =>
        photos.Count is < 1 or > DrawingLimits.MaxPhotos
            ? Refusals.Arguments($"There are {photos.Count} photos; a picture is drawn from 1 to {DrawingLimits.MaxPhotos}.", "Send the photos it needs; imagery_generate draws from words alone.")
            : photos.Select(photo => files.ProblemOfPicture("A photo", photo)).FirstOrDefault(problem => problem is not null);

    private static JobProgress? StageOf(DrawingReport report) => report.State switch
    {
        DrawingState.Waiting => WorkStages.Waiting(report.QueuedAhead),
        DrawingState.Drawing => WorkStages.Doing("drawing"),
        _ => null
    };
}
