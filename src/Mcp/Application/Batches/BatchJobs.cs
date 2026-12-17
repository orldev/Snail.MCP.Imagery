using Snail.MCP.Imagery.Application.Cutouts;
using Snail.MCP.Imagery.Application.Enlargements;
using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.Batches;
using Snail.MCP.Imagery.Domain.Cutouts;
using Snail.MCP.Imagery.Domain.Enlargements;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Enlargements;
using Snail.Toolkit.Imagery.History;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>Does the same to many pictures of this machine in one job.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="history">Asked what earlier calls have done already.</param>
/// <param name="cutouts">Cuts the subject out of one picture.</param>
/// <param name="enlargements">Makes one picture larger.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class BatchJobs(ILocalFiles files, IWorkHistory history, CutoutJobs cutouts, EnlargementJobs enlargements, IImageryClient? imagery = null)
{
    /// <summary>Cutting the subject out of every picture, or what is wrong with the parameters.</summary>
    public Answer<JobWork<BatchResult<BatchedPicture>>> Of(CutoutBatchParameters parameters)
    {
        PictureStep step = new(WorkKind.Cutout, ModelPurpose.Subject, parameters.IsMasked ? 2 : 1, IsSame, (placed, token) => CutOutAsync(placed, parameters, token));

        return Of(parameters, step);

        bool IsSame(PastWork work) => work.Entry.Boxes.Count == 0 && (!parameters.IsMasked || work.Files.Count > 1);
    }

    /// <summary>Making every picture larger, or what is wrong with the parameters.</summary>
    public Answer<JobWork<BatchResult<BatchedPicture>>> Of(EnlargementBatchParameters parameters)
    {
        if (parameters.Scale is < EnlargementLimits.MinScale or > EnlargementLimits.MaxScale)
            return Refusals.Arguments($"scale is {parameters.Scale}; it is from {EnlargementLimits.MinScale} to {EnlargementLimits.MaxScale}.", "Send how many times longer each side becomes.");

        PictureStep step = new(WorkKind.Enlargement, ModelPurpose.Enlarging, 1, work => work.Entry.Scale == parameters.Scale, (placed, token) => EnlargeAsync(placed, parameters, token));

        return Of(parameters, step);
    }

    private Answer<JobWork<BatchResult<BatchedPicture>>> Of(BatchParameters parameters, PictureStep step)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if (files.ProblemOfFolder(parameters.Folder) is { } problem)
            return problem;

        List<ReadOnlyMemory<byte>> previews = [];
        JobWork<BatchResult<BatchedPicture>> work = new((progress, token) => RunAsync(imagery.Models, parameters, step, previews, progress, token)) { Previews = previews };

        return Answer.Ok(work);
    }

    private async Task<Answer<BatchResult<BatchedPicture>>> RunAsync(
        IModels models,
        BatchParameters parameters,
        PictureStep step,
        List<ReadOnlyMemory<byte>> previews,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        try
        {
            Answer<IReadOnlyList<PlacedPicture>> named = files.Place(parameters.Pictures, parameters.Folder, cancellationToken);

            if (!named.TryGet(out IReadOnlyList<PlacedPicture>? pictures))
                return named.As<BatchResult<BatchedPicture>>();

            if (await BatchModels.ProblemOfAsync(models, parameters.Model, step.Purpose, cancellationToken) is { } problem)
                return problem;

            EarlierWork earlier = new(files, DoneBefore(parameters, step, cancellationToken), step.Results);
            BatchRun<PlacedPicture, BatchedPicture> run = new(new BatchStep<PlacedPicture, BatchedPicture>(placed => placed.Picture, earlier.FindAsync, step.RunAsync), pictures, progress);
            Answer<BatchResult<BatchedPicture>> answer = await run.RunAsync(Path.GetFullPath(parameters.Folder), cancellationToken);
            previews.AddRange(run.Previews);

            return answer;
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    private IEnumerable<PastWork> DoneBefore(BatchParameters parameters, PictureStep step, CancellationToken cancellationToken)
    {
        bool isAnyModel = string.IsNullOrWhiteSpace(parameters.Model);

        return history.Search(HistorySearch.AllOf(step.Kind), cancellationToken).Where(work => step.IsSame(work) && (isAnyModel || work.Entry.Model == parameters.Model));
    }

    private async Task<Answer<MadeItem<BatchedPicture>>> CutOutAsync(PlacedPicture placed, CutoutBatchParameters parameters, CancellationToken cancellationToken)
    {
        CutoutParameters one = new(placed.Picture, placed.File) { IsMasked = parameters.IsMasked, Model = parameters.Model, Urgency = parameters.Urgency };
        Answer<JobWork<CutoutResult>> asked = cutouts.Of(one);

        if (!asked.TryGet(out JobWork<CutoutResult>? work))
            return asked.As<MadeItem<BatchedPicture>>();

        Answer<CutoutResult> ended = await work.RunAsync(new Progress<JobProgress>(), cancellationToken);

        return ended.Map(result => Made(placed, result.Cutouts[0].File, result.Cutouts[0].Mask, work.Previews[0]));
    }

    private async Task<Answer<MadeItem<BatchedPicture>>> EnlargeAsync(PlacedPicture placed, EnlargementBatchParameters parameters, CancellationToken cancellationToken)
    {
        EnlargementParameters one = new(placed.Picture, placed.File, parameters.Scale) { Model = parameters.Model, Urgency = parameters.Urgency };
        Answer<JobWork<EnlargementResult>> asked = enlargements.Of(one);

        if (!asked.TryGet(out JobWork<EnlargementResult>? work))
            return asked.As<MadeItem<BatchedPicture>>();

        Answer<EnlargementResult> ended = await work.RunAsync(new Progress<JobProgress>(), cancellationToken);

        return ended.Map(result => Made(placed, result.File, mask: null, work.Previews[0]));
    }

    private static MadeItem<BatchedPicture> Made(PlacedPicture placed, string file, string? mask, ReadOnlyMemory<byte> preview) =>
        new(new BatchedPicture(placed.Picture, file, mask, IsSkipped: false), [new ShownPicture(file, preview)]);
}
