using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain;
using Snail.MCP.Imagery.Domain.Enlargements;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.MCP.Imagery.Application.Enlargements;

/// <summary>Makes pictures of this machine larger on the Imagery server.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="history">Told which file an enlargement began with and which it was saved as.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class EnlargementJobs(ILocalFiles files, IWorkHistory history, IImageryClient? imagery = null)
{
    /// <summary>The enlarging, or what is wrong with its parameters.</summary>
    public Answer<JobWork<EnlargementResult>> Of(EnlargementParameters parameters)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if ((files.ProblemOfPicture("picture", parameters.Picture) ?? files.ProblemOfPlace(parameters.File, PictureFile.Extension)) is { } problem)
            return problem;

        List<ReadOnlyMemory<byte>> previews = [];
        JobWork<EnlargementResult> work = new((progress, token) => EnlargeAsync(imagery.Enlargements, parameters, previews, progress, token)) { Previews = previews };

        return Answer.Ok(work);
    }

    private async Task<Answer<EnlargementResult>> EnlargeAsync(
        IEnlargements enlargements,
        EnlargementParameters parameters,
        List<ReadOnlyMemory<byte>> previews,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        try
        {
            Answer<ReadOnlyMemory<byte>> read = await files.ReadAsync(parameters.Picture, cancellationToken);

            if (!read.TryGet(out ReadOnlyMemory<byte> small))
                return read.As<EnlargementResult>();

            EnlargementReport report = await enlargements.EnlargeAsync(small, parameters.ToRequest(), new WorkProgress<EnlargementReport>(progress, StageOf), cancellationToken);

            if (report.Failure is { } failure)
                return Refusals.Of(failure);

            history.AddSources(report.Id, [WorkFile.Of(1, parameters.Picture, small.Span)]);
            progress.Report(WorkStages.Saving);
            byte[]? preview = await enlargements.ReadPictureAsync(report.Id, PictureVariant.Preview, cancellationToken);
            byte[]? large = await enlargements.ReadPictureAsync(report.Id, PictureVariant.Original, cancellationToken);

            if (preview is null || large is null)
                return Refusals.Vanished($"the picture of the enlargement {report.Id}");

            Answer<string> written = await files.SaveAsync(parameters.File, large, cancellationToken);

            if (!written.TryGet(out string? place))
                return Refusals.Unsaved($"The larger picture cannot be saved: {written.Error}", "Name a file in a folder this machine can write to.");

            history.AddFile(report.Id, WorkFile.Of(1, place, large));
            previews.Add(preview);
            await ServerCleanup.DropAsync(token => enlargements.TryRemoveAsync(report.Id, token), cancellationToken);
            double seconds = ServerCleanup.SecondsBetween(report.StartedAt, report.EndedAt);

            return Answer.Ok(new EnlargementResult(place, report.Width, report.Height, report.Model, report.Engine, seconds));
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    private static JobProgress? StageOf(EnlargementReport report) => report.State switch
    {
        EnlargementState.Waiting => WorkStages.Waiting(report.QueuedAhead),
        EnlargementState.Enlarging => WorkStages.Doing("enlarging"),
        _ => null
    };
}
