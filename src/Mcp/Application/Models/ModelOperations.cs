using System.Globalization;
using Snail.MCP.Imagery.Domain.Models;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Application.Models;

/// <summary>Brings models to the Imagery server and takes them away.</summary>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class ModelOperations(IImageryClient? imagery = null)
{
    private const double Gigabyte = 1e9;

    /// <summary>The models of the server, installed or not, and the weights on its disk that are of none of them.</summary>
    public async Task<Answer<ModelList>> AllAsync(CancellationToken cancellationToken)
    {
        if (imagery is null)
            return Refusals.NoServer;

        try
        {
            IReadOnlyList<ImageryModel> listed = await imagery.Models.GetAllAsync(cancellationToken);
            IReadOnlyList<UnlistedModel> unlisted = await imagery.Models.GetUnlistedAsync(cancellationToken);

            return Answer.Ok(new ModelList(listed, unlisted));
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    /// <summary>Puts a model of Hugging Face on the list of the server.</summary>
    /// <param name="repository">Its repository there, as owner/name.</param>
    /// <param name="purpose">What to use it for; what it does when null.</param>
    /// <param name="baseModel">The model it was made from; what its page says when null.</param>
    /// <param name="cancellationToken">Stops the asking.</param>
    public async Task<Answer<ImageryModel>> AddAsync(string repository, AddedPurpose? purpose, string? baseModel, CancellationToken cancellationToken)
    {
        if (imagery is null)
            return Refusals.NoServer;

        ModelAddition addition = new()
        {
            Repository = repository,
            BaseModel = baseModel,
            Purpose = purpose switch
            {
                AddedPurpose.Drawing => ModelPurpose.Drawing,
                AddedPurpose.Editing => ModelPurpose.Editing,
                _ => null
            }
        };

        try
        {
            return Answer.Ok(await imagery.Models.AddAsync(addition, cancellationToken));
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    /// <summary>The download of a model to the server, or what is wrong with its name.</summary>
    public Answer<JobWork<ImageryModel>> Installing(string name)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if (ProblemOf(name) is { } problem)
            return problem;

        return Answer.Ok(new JobWork<ImageryModel>((progress, token) => InstallAsync(imagery.Models, name, progress, token)));
    }

    /// <summary>Deletes a model from the server.</summary>
    public async Task<Answer<RemovedModel>> RemoveAsync(string name, bool evenIfUsed, CancellationToken cancellationToken)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if (ProblemOf(name) is { } problem)
            return problem;

        try
        {
            return await imagery.Models.TryRemoveAsync(name, evenIfUsed, cancellationToken)
                ? Answer.Ok(new RemovedModel(name))
                : Refusals.NotFound($"The server has no model '{name}' to remove.", "imagery_models lists the models and says which are installed.");
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    private static async Task<Answer<ImageryModel>> InstallAsync(IModels models, string name, IProgress<JobProgress> progress, CancellationToken cancellationToken)
    {
        try
        {
            ImageryModel model = await models.InstallAsync(name, new WorkProgress<ImageryModel>(progress, StageOf), cancellationToken);

            return model.Installation?.Failure is { } failure ? Refusals.Of(failure) : Answer.Ok(model);
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    private static JobProgress? StageOf(ImageryModel model)
    {
        if (model.Installation is not { Failure: null } installation)
            return null;

        string done = string.Create(CultureInfo.InvariantCulture, $"{installation.DoneBytes / Gigabyte:F1} of {model.Bytes / Gigabyte:F1} GB");

        return new JobProgress(installation.DoneBytes, model.Bytes, $"downloading, {done}");
    }

    private static AnswerFailure? ProblemOf(string name) =>
        string.IsNullOrWhiteSpace(name) ? Refusals.Arguments("name is empty.", "Name a model imagery_models lists.") : null;
}
