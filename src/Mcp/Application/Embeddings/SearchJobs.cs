using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>Finds among pictures of this machine those that words describe or that are like another one.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="embedder">The vectors of pictures.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class SearchJobs(ILocalFiles files, PictureEmbedder embedder, IImageryClient? imagery = null)
{
    /// <summary>The search, or what is wrong with its parameters.</summary>
    public Answer<JobWork<SearchResult>> Of(SearchParameters parameters)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if (ProblemOf(parameters) is { } problem)
            return problem;

        return Answer.Ok(new JobWork<SearchResult>((progress, token) => FindAsync(imagery, parameters, progress, token)));
    }

    private async Task<Answer<SearchResult>> FindAsync(IImageryClient server, SearchParameters parameters, IProgress<JobProgress> progress, CancellationToken cancellationToken)
    {
        string? pattern = string.IsNullOrWhiteSpace(parameters.Like) ? null : Path.GetFullPath(parameters.Like);

        try
        {
            Answer<IReadOnlyList<string>> named = files.Find(parameters.Pictures, pattern, cancellationToken);

            if (!named.TryGet(out IReadOnlyList<string>? pictures))
                return named.As<SearchResult>();

            Answer<EmbeddingModel> known = await EmbeddingModels.FindAsync(server.Models, parameters.Model, cancellationToken);

            if (!known.TryGet(out EmbeddingModel? model))
                return known.As<SearchResult>();

            Answer<ReadOnlyMemory<float>> looked = await LookedForAsync(server.Embeddings, parameters, pattern, model, progress, cancellationToken);

            if (!looked.TryGet(out ReadOnlyMemory<float> wanted))
                return looked.As<SearchResult>();

            EmbeddedPictures embedded = await embedder.OfAsync(server.Embeddings, pictures, model, progress, cancellationToken);

            if (embedded.Vectors.Count == 0)
                return UnreadablePictures.AllOf(embedded.Unread);

            IReadOnlyList<FoundPicture> nearest = NearestOf(embedded.Vectors, wanted, parameters.Most);

            return Answer.Ok(new SearchResult(nearest, embedded.Vectors.Count, embedded.Sent, embedded.Unread.Count, embedded.FirstUnread, model.Name));
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    private static IReadOnlyList<FoundPicture> NearestOf(IReadOnlyList<PictureVector> pictures, ReadOnlyMemory<float> wanted, int most)
    {
        IEnumerable<FoundPicture> compared = pictures.Select(picture => new FoundPicture(picture.File, Similarity.Of(picture.Vector.Span, wanted.Span)));

        return [.. compared.OrderByDescending(picture => picture.Similarity).Take(most)];
    }

    /// <summary>The vector of the picture or of the words the search goes by.</summary>
    private async Task<Answer<ReadOnlyMemory<float>>> LookedForAsync(
        IEmbeddings embeddings,
        SearchParameters parameters,
        string? pattern,
        EmbeddingModel model,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        if (pattern is null)
        {
            IReadOnlyList<TextVector> words = await TextEmbedder.OfAsync(embeddings, [parameters.Words!], model, cancellationToken);

            return Answer.Ok(words[0].Vector);
        }

        EmbeddedPictures looked = await embedder.OfAsync(embeddings, [pattern], model, progress, cancellationToken);

        return looked.Vectors is [var picture]
            ? Answer.Ok(picture.Vector)
            : Refusals.Arguments($"The picture of like cannot be read: {looked.Unread[0].Reason}", "Name another picture in like.");
    }

    private AnswerFailure? ProblemOf(SearchParameters parameters)
    {
        bool hasPattern = !string.IsNullOrWhiteSpace(parameters.Like);

        if (hasPattern != string.IsNullOrWhiteSpace(parameters.Words))
            return Refusals.Arguments("A search goes by words or by like, one of the two.", "Say in words what the pictures show, or name in like a picture they are alike to.");

        if (parameters.Most is < 1 or > SearchParameters.MaxFound)
            return Refusals.Arguments($"most is {parameters.Most}; it is from 1 to {SearchParameters.MaxFound}.", "Send how many of the nearest pictures to answer with.");

        return hasPattern ? files.ProblemOfPicture("like", parameters.Like!) : null;
    }
}
