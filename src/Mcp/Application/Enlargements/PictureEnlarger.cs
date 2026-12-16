using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain;
using Snail.MCP.Imagery.Domain.Enlargements;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.MCP.Imagery.Application.Enlargements;

/// <summary>Makes pictures of this machine larger on the Imagery server.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class PictureEnlarger(ILocalFiles files, IImageryClient? imagery = null)
{
    /// <summary>The enlarging of an order, or what is wrong with the order.</summary>
    public Answer<Errand<EnlargedPicture>> Of(EnlargementOrder order)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if ((files.ProblemOfPicture("picture", order.Picture) ?? files.ProblemOfPlace(order.File, PictureFile.Extension)) is { } problem)
            return problem;

        List<ReadOnlyMemory<byte>> previews = [];
        Errand<EnlargedPicture> errand = new((progress, token) => EnlargeAsync(imagery.Enlargements, order, previews, progress, token)) { Previews = previews };

        return Answer.Ok(errand);
    }

    private async Task<Answer<EnlargedPicture>> EnlargeAsync(
        IEnlargements enlargements,
        EnlargementOrder order,
        List<ReadOnlyMemory<byte>> previews,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        try
        {
            Answer<ReadOnlyMemory<byte>> read = await files.ReadAsync(order.Picture, cancellationToken);

            if (!read.TryGet(out ReadOnlyMemory<byte> small))
                return read.As<EnlargedPicture>();

            EnlargementReport report = await enlargements.EnlargeAsync(small, order.ToRequest(), new WorkProgress<EnlargementReport>(progress, StageOf), cancellationToken);

            if (report.Failure is { } failure)
                return Refusals.Of(failure);

            progress.Report(WorkStages.Saving);
            byte[]? preview = await enlargements.ReadPictureAsync(report.Id, PictureForm.Preview, cancellationToken);
            byte[]? large = await enlargements.ReadPictureAsync(report.Id, PictureForm.Original, cancellationToken);

            if (preview is null || large is null)
                return Refusals.Vanished($"the picture of the enlargement {report.Id}");

            Answer<string> written = await files.SaveAsync(order.File, large, cancellationToken);

            if (!written.TryGet(out string? place))
                return Refusals.Unsaved($"The larger picture cannot be saved: {written.Error}", "Name a file in a folder this machine can write to.");

            previews.Add(preview);
            await ServerCopies.DropAsync(token => enlargements.TryRemoveAsync(report.Id, token), cancellationToken);
            double seconds = ServerCopies.SecondsBetween(report.StartedAt, report.EndedAt);

            return Answer.Ok(new EnlargedPicture(place, report.Width, report.Height, report.Model, report.Engine, seconds));
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    private static JobProgress? StageOf(EnlargementReport report) => report.State switch
    {
        EnlargementState.Waiting => WorkStages.Waiting(report.Ahead),
        EnlargementState.Enlarging => WorkStages.Doing("enlarging"),
        _ => null
    };
}
