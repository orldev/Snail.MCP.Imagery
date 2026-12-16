using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain;
using Snail.MCP.Imagery.Domain.Drawings;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.MCP.Imagery.Application.Drawings;

/// <summary>Draws pictures on the Imagery server and saves them on this machine.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class PictureDrawer(ILocalFiles files, IImageryClient? imagery = null)
{
    /// <summary>The drawing of an order from its words alone, or what is wrong with the order.</summary>
    public Answer<Errand<Generated>> FromWords(DrawingOrder order)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if (ProblemOf(order) is { } problem)
            return problem;

        DrawingRequest request = order.ToRequest();

        return Answer.Ok(Drawing(imagery, order, async (told, token) => Answer.Ok(await imagery.Drawings.DrawAsync(request, told, token))));
    }

    /// <summary>The drawing of an order from photos and its words about them, or what is wrong with the order.</summary>
    public Answer<Errand<Generated>> FromPhotos(IReadOnlyList<string> photos, DrawingOrder order)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if ((ProblemOf(photos) ?? ProblemOf(order)) is { } problem)
            return problem;

        return Answer.Ok(Drawing(imagery, order, (told, token) => EditAsync(imagery, photos, order.ToRequest(), told, token)));
    }

    private Errand<Generated> Drawing(IImageryClient server, DrawingOrder order, Func<IProgress<DrawingReport>, CancellationToken, Task<Answer<DrawingReport>>> drawAsync)
    {
        List<ReadOnlyMemory<byte>> previews = [];

        return new Errand<Generated>((progress, token) => DrawAsync(server, order.File, previews, drawAsync, progress, token)) { Previews = previews };
    }

    private async Task<Answer<DrawingReport>> EditAsync(
        IImageryClient server,
        IReadOnlyList<string> photos,
        DrawingRequest request,
        IProgress<DrawingReport> told,
        CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<byte>> sent = [];

        foreach (string photo in photos)
        {
            Answer<ReadOnlyMemory<byte>> read = await files.ReadAsync(photo, cancellationToken);

            if (!read.TryGet(out ReadOnlyMemory<byte> bytes))
                return read.As<DrawingReport>();

            sent.Add(bytes);
        }

        return Answer.Ok(await server.Drawings.EditAsync(sent, request, told, cancellationToken));
    }

    private async Task<Answer<Generated>> DrawAsync(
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
                return drawn.As<Generated>();

            if (report.Failure is { } failure)
                return Refusals.Of(failure);

            progress.Report(WorkStages.Saving);

            foreach (DrawnPicture picture in report.Pictures)
            {
                if (await SaveAsync(server.Drawings, report, picture, file, saved, previews, cancellationToken) is { } unsaved)
                    return Refusals.Beside(unsaved, saved.Select(one => one.File));
            }

            await ServerCopies.DropAsync(token => server.Drawings.TryRemoveAsync(report.Id, token), cancellationToken);
            double seconds = ServerCopies.SecondsBetween(report.StartedAt, report.EndedAt);

            return Answer.Ok(new Generated(saved, report.Model, report.Steps, report.Engine, seconds));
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
        byte[]? preview = await drawings.ReadPictureAsync(report.Id, picture.Number, PictureForm.Preview, cancellationToken);
        byte[]? original = await drawings.ReadPictureAsync(report.Id, picture.Number, PictureForm.Original, cancellationToken);

        if (preview is null || original is null)
            return Refusals.Vanished($"picture {picture.Number} of the drawing {report.Id}");

        Answer<string> written = await files.SaveAsync(file, original, cancellationToken);

        if (!written.TryGet(out string? place))
            return Refusals.Unsaved($"The pictures are drawn and cannot be saved: {written.Error}", HintToSave(report));

        saved.Add(new SavedPicture(place, picture.Seed, picture.Width, picture.Height));
        previews.Add(preview);

        return null;
    }

    private static string HintToSave(DrawingReport report)
    {
        string kept = report.KeptUntil is { } until ? $" The server keeps them until {until:u} as the drawing {report.Id}." : "";

        return $"Name a file in a folder this machine can write to and draw again with the same seeds.{kept}";
    }

    /// <remarks>What the server checks is left to the server; here is only what it never hears of.</remarks>
    private AnswerFailure? ProblemOf(DrawingOrder order)
    {
        if (order.Count is < 1 or > DrawingLimits.MostSeeds)
            return Refusals.Arguments($"count is {order.Count}; it is from 1 to {DrawingLimits.MostSeeds}.", "Draw the rest with another call.");

        if (order.Seeds.Count > 0 && order.Count != 1 && order.Count != order.Seeds.Count)
            return Refusals.Arguments($"count is {order.Count} and there are {order.Seeds.Count} seeds; every seed draws one picture.", "Send the seeds without count, or count without seeds.");

        return files.ProblemOfPlace(order.File, PictureFile.Extension);
    }

    private AnswerFailure? ProblemOf(IReadOnlyList<string> photos) =>
        photos.Count is < 1 or > DrawingLimits.MostPhotos
            ? Refusals.Arguments($"There are {photos.Count} photos; a picture is drawn from 1 to {DrawingLimits.MostPhotos}.", "Send the photos it needs; imagery_generate draws from words alone.")
            : photos.Select(photo => files.ProblemOfPicture("A photo", photo)).FirstOrDefault(problem => problem is not null);

    private static JobProgress? StageOf(DrawingReport report) => report.State switch
    {
        DrawingState.Waiting => WorkStages.Waiting(report.Ahead),
        DrawingState.Drawing => WorkStages.Doing("drawing"),
        _ => null
    };
}
