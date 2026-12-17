using Snail.MCP.Imagery.Application.Drawings;
using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain;
using Snail.MCP.Imagery.Domain.Batches;
using Snail.MCP.Imagery.Domain.Drawings;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.History;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>Draws many pictures, each from words of its own, in one job.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="history">Asked what earlier calls have drawn already.</param>
/// <param name="drawings">Draws one of them.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class DrawingBatchJobs(ILocalFiles files, IWorkHistory history, DrawingJobs drawings, IImageryClient? imagery = null)
{
    /// <summary>The drawing of all of them, or what is wrong with the parameters.</summary>
    public Answer<JobWork<BatchResult<BatchedDrawing>>> Of(DrawingBatchParameters parameters)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if ((ProblemOf(parameters.Drawings) ?? files.ProblemOfFolder(parameters.Folder) ?? ProblemOfEach(parameters)) is { } problem)
            return problem;

        List<ReadOnlyMemory<byte>> previews = [];
        JobWork<BatchResult<BatchedDrawing>> work = new((progress, token) => RunAsync(imagery.Models, parameters, previews, progress, token)) { Previews = previews };

        return Answer.Ok(work);
    }

    private async Task<Answer<BatchResult<BatchedDrawing>>> RunAsync(
        IModels models,
        DrawingBatchParameters parameters,
        List<ReadOnlyMemory<byte>> previews,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        try
        {
            if (await BatchModels.ProblemOfAsync(models, parameters.Model, ModelPurpose.Drawing, cancellationToken) is { } problem)
                return problem;

            string folder = Path.GetFullPath(parameters.Folder);
            IEnumerable<string> wanted = parameters.Drawings.Select(drawing => One(drawing, parameters, folder).File);
            EarlierDrawings earlier = new(files, history.Search(HistorySearch.AllOf(WorkKind.Drawing), cancellationToken), wanted);
            BatchStep<WantedDrawing, BatchedDrawing> step = new(
                drawing => drawing.Name,
                (drawing, _) => Task.FromResult(earlier.Find(drawing.Name, One(drawing, parameters, folder))),
                (drawing, token) => DrawAsync(drawing.Name, One(drawing, parameters, folder), token));

            BatchRun<WantedDrawing, BatchedDrawing> run = new(step, parameters.Drawings, progress);
            Answer<BatchResult<BatchedDrawing>> answer = await run.RunAsync(folder, cancellationToken);
            previews.AddRange(run.Previews);

            return answer;
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    private async Task<Answer<MadeItem<BatchedDrawing>>> DrawAsync(string name, DrawingParameters one, CancellationToken cancellationToken)
    {
        Answer<JobWork<DrawingResult>> asked = drawings.FromWords(one);

        if (!asked.TryGet(out JobWork<DrawingResult>? work))
            return asked.As<MadeItem<BatchedDrawing>>();

        Answer<DrawingResult> ended = await work.RunAsync(new Progress<JobProgress>(), cancellationToken);

        return ended.Map(result => new MadeItem<BatchedDrawing>(
            new BatchedDrawing(name, result.Pictures, IsSkipped: false),
            [.. result.Pictures.Zip(work.Previews, (picture, preview) => new ShownPicture(picture.File, preview))]));
    }

    private static DrawingParameters One(WantedDrawing drawing, DrawingBatchParameters batch, string folder) =>
        new(drawing.Prompt, Path.Combine(folder, PictureFile.NameOf(drawing.Name)))
        {
            Count = drawing.Count ?? (drawing.Seeds is { Count: > 0 } seeds ? seeds.Count : batch.Count),
            Seeds = drawing.Seeds ?? [],
            Width = drawing.Width ?? batch.Width,
            Height = drawing.Height ?? batch.Height,
            Steps = batch.Steps,
            Model = batch.Model,
            Urgency = batch.Urgency
        };

    /// <remarks>Said before the first is drawn, so that a slip in the last line does not show after half an hour; what only the server checks fails that drawing alone.</remarks>
    private AnswerFailure? ProblemOfEach(DrawingBatchParameters parameters)
    {
        string folder = Path.GetFullPath(parameters.Folder);

        foreach (WantedDrawing drawing in parameters.Drawings)
        {
            Answer<JobWork<DrawingResult>> asked = drawings.FromWords(One(drawing, parameters, folder));

            if (!asked.TryGet(out _))
                return Answer.Failed($"{drawing.Name}: {asked.Error}", asked.Hint, asked.Type);
        }

        return null;
    }

    private static AnswerFailure? ProblemOf(IReadOnlyList<WantedDrawing> wanted)
    {
        if (wanted.Count is < 1 or > BatchLimits.MaxDrawings)
            return Refusals.Arguments($"There are {wanted.Count} drawings; a batch has from 1 to {BatchLimits.MaxDrawings}.", "Send each as {name, prompt}, and the rest with another call.");

        if (wanted.FirstOrDefault(drawing => !PictureFile.IsName(drawing.Name)) is { } unnamed)
            return Refusals.Arguments($"'{unnamed.Name}' is no name for a file.", "Give each drawing the name of its file in folder, such as lemon or fruit/lemon.");

        if (wanted.FirstOrDefault(drawing => string.IsNullOrWhiteSpace(drawing.Prompt)) is { } wordless)
            return Refusals.Arguments($"The drawing '{wordless.Name}' has no prompt.", "Say in its prompt what the picture shows.");

        IGrouping<string, WantedDrawing>? twice = wanted
            .GroupBy(drawing => PictureFile.NameOf(drawing.Name), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);

        return twice is null
            ? null
            : Refusals.Arguments($"Two drawings are named '{twice.First().Name}'.", "Give each a name of its own, or ask for several pictures of one with count.");
    }
}
