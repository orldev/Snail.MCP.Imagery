using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>Finds among pictures of this machine those that words describe or that are like another one.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="vectors">The vectors of pictures.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class PictureSearch(ILocalFiles files, PictureVectors vectors, IImageryClient? imagery = null)
{
    /// <summary>The search of an order, or what is wrong with the order.</summary>
    public Answer<Errand<FoundPictures>> Of(SearchOrder order)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if (ProblemOf(order) is { } problem)
            return problem;

        return Answer.Ok(new Errand<FoundPictures>((progress, token) => FindAsync(imagery, order, progress, token)));
    }

    private async Task<Answer<FoundPictures>> FindAsync(IImageryClient server, SearchOrder order, IProgress<JobProgress> progress, CancellationToken cancellationToken)
    {
        string? pattern = string.IsNullOrWhiteSpace(order.Like) ? null : Path.GetFullPath(order.Like);

        try
        {
            Answer<IReadOnlyList<string>> named = files.Find(order.Pictures, pattern, cancellationToken);

            if (!named.TryGet(out IReadOnlyList<string>? pictures))
                return named.As<FoundPictures>();

            Answer<VectorMaker> known = await VectorMakers.FindAsync(server.Models, order.Model, cancellationToken);

            if (!known.TryGet(out VectorMaker? maker))
                return known.As<FoundPictures>();

            Answer<ReadOnlyMemory<float>> looked = await LookedForAsync(server.Embeddings, order, pattern, maker, progress, cancellationToken);

            if (!looked.TryGet(out ReadOnlyMemory<float> wanted))
                return looked.As<FoundPictures>();

            EmbeddedPictures embedded = await vectors.OfAsync(server.Embeddings, pictures, maker, progress, cancellationToken);

            if (embedded.Vectors.Count == 0)
                return Unreadable.AllOf(embedded.Unread);

            IReadOnlyList<FoundPicture> nearest = NearestOf(embedded.Vectors, wanted, order.Most);

            return Answer.Ok(new FoundPictures(nearest, embedded.Vectors.Count, embedded.Sent, embedded.Unread.Count, embedded.FirstUnread, maker.Model));
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    private static IReadOnlyList<FoundPicture> NearestOf(IReadOnlyList<KeptPicture> pictures, ReadOnlyMemory<float> wanted, int most)
    {
        IEnumerable<FoundPicture> compared = pictures.Select(picture => new FoundPicture(picture.File, Likeness.Of(picture.Vector.Span, wanted.Span)));

        return [.. compared.OrderByDescending(picture => picture.Likeness).Take(most)];
    }

    /// <summary>The vector of the picture or of the words the search goes by.</summary>
    private async Task<Answer<ReadOnlyMemory<float>>> LookedForAsync(
        IEmbeddings embeddings,
        SearchOrder order,
        string? pattern,
        VectorMaker maker,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        if (pattern is null)
        {
            IReadOnlyList<KeptText> words = await TextVectors.OfAsync(embeddings, [order.Words!], maker, cancellationToken);

            return Answer.Ok(words[0].Vector);
        }

        EmbeddedPictures looked = await vectors.OfAsync(embeddings, [pattern], maker, progress, cancellationToken);

        return looked.Vectors is [var picture]
            ? Answer.Ok(picture.Vector)
            : Refusals.Arguments($"The picture of like cannot be read: {looked.Unread[0].Reason}", "Name another picture in like.");
    }

    private AnswerFailure? ProblemOf(SearchOrder order)
    {
        bool hasPattern = !string.IsNullOrWhiteSpace(order.Like);

        if (hasPattern != string.IsNullOrWhiteSpace(order.Words))
            return Refusals.Arguments("A search goes by words or by like, one of the two.", "Say in words what the pictures show, or name in like a picture they are alike to.");

        if (order.Most is < 1 or > SearchOrder.MostFound)
            return Refusals.Arguments($"most is {order.Most}; it is from 1 to {SearchOrder.MostFound}.", "Send how many of the nearest pictures to answer with.");

        return hasPattern ? files.ProblemOfPicture("like", order.Like!) : null;
    }
}
