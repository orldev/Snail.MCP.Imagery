using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>Turns pictures and texts into vectors and saves them in one file.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="embedder">The vectors of pictures.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class EmbeddingJobs(ILocalFiles files, PictureEmbedder embedder, IImageryClient? imagery = null)
{
    /// <summary>The making of vectors, or what is wrong with its parameters.</summary>
    public Answer<JobWork<EmbeddingResult>> Of(EmbeddingParameters parameters)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if (parameters.Pictures.Count == 0 && parameters.Texts.Count == 0)
            return Refusals.Arguments("There is nothing to turn into vectors.", "Name pictures, texts or both.");

        if (files.ProblemOfPlace(parameters.File, VectorFile.Extension) is { } problem)
            return problem;

        return Answer.Ok(new JobWork<EmbeddingResult>((progress, token) => SaveAsync(imagery, parameters, progress, token)));
    }

    private async Task<Answer<EmbeddingResult>> SaveAsync(IImageryClient server, EmbeddingParameters parameters, IProgress<JobProgress> progress, CancellationToken cancellationToken)
    {
        try
        {
            Answer<IReadOnlyList<string>> named = parameters.Pictures.Count == 0 ? Answer.Ok<IReadOnlyList<string>>([]) : files.Find(parameters.Pictures, excluded: null, cancellationToken);

            if (!named.TryGet(out IReadOnlyList<string>? pictures))
                return named.As<EmbeddingResult>();

            Answer<EmbeddingModel> known = await EmbeddingModels.FindAsync(server.Models, parameters.Model, cancellationToken);

            if (!known.TryGet(out EmbeddingModel? model))
                return known.As<EmbeddingResult>();

            IReadOnlyList<TextVector> texts = await TextEmbedder.OfAsync(server.Embeddings, parameters.Texts, model, cancellationToken);
            EmbeddedPictures embedded = await embedder.OfAsync(server.Embeddings, pictures, model, progress, cancellationToken);

            if (texts.Count == 0 && embedded.Vectors.Count == 0)
                return UnreadablePictures.AllOf(embedded.Unread);

            int dimensions = texts.Count > 0 ? texts[0].Vector.Length : embedded.Vectors[0].Vector.Length;
            VectorFile kept = new(model.Name, model.Revision, dimensions, embedded.Vectors, texts);
            Answer<string> written = await files.SaveAsync(parameters.File, kept, cancellationToken);

            return written.TryGet(out string? place)
                ? Answer.Ok(Saved(place, kept, embedded))
                : Refusals.Unsaved($"The vectors are made and cannot be saved: {written.Error}", "Name a file in a folder this machine can write to.");
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    private static EmbeddingResult Saved(string place, VectorFile kept, EmbeddedPictures embedded) => new(
        place,
        kept.Pictures.Count,
        kept.Texts.Count,
        kept.Dimensions,
        kept.Model,
        kept.Revision,
        embedded.Sent,
        embedded.Unread.Count,
        embedded.FirstUnread);
}
