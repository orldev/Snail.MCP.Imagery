using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>Turns pictures and texts into vectors and saves them in one file.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="vectors">The vectors of pictures.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
public sealed class VectorKeeper(ILocalFiles files, PictureVectors vectors, IImageryClient? imagery = null)
{
    /// <summary>The making of an order, or what is wrong with the order.</summary>
    public Answer<Errand<SavedVectors>> Of(VectorOrder order)
    {
        if (imagery is null)
            return Refusals.NoServer;

        if (order.Pictures.Count == 0 && order.Texts.Count == 0)
            return Refusals.Arguments("There is nothing to turn into vectors.", "Name pictures, texts or both.");

        if (files.ProblemOfPlace(order.File, VectorFile.Extension) is { } problem)
            return problem;

        return Answer.Ok(new Errand<SavedVectors>((progress, token) => SaveAsync(imagery, order, progress, token)));
    }

    private async Task<Answer<SavedVectors>> SaveAsync(IImageryClient server, VectorOrder order, IProgress<JobProgress> progress, CancellationToken cancellationToken)
    {
        try
        {
            Answer<IReadOnlyList<string>> named = order.Pictures.Count == 0 ? Answer.Ok<IReadOnlyList<string>>([]) : files.Find(order.Pictures, excluded: null, cancellationToken);

            if (!named.TryGet(out IReadOnlyList<string>? pictures))
                return named.As<SavedVectors>();

            Answer<VectorMaker> known = await VectorMakers.FindAsync(server.Models, order.Model, cancellationToken);

            if (!known.TryGet(out VectorMaker? maker))
                return known.As<SavedVectors>();

            IReadOnlyList<KeptText> texts = await TextVectors.OfAsync(server.Embeddings, order.Texts, maker, cancellationToken);
            EmbeddedPictures embedded = await vectors.OfAsync(server.Embeddings, pictures, maker, progress, cancellationToken);

            if (texts.Count == 0 && embedded.Vectors.Count == 0)
                return Unreadable.AllOf(embedded.Unread);

            int dimensions = texts.Count > 0 ? texts[0].Vector.Length : embedded.Vectors[0].Vector.Length;
            VectorFile kept = new(maker.Model, maker.Revision, dimensions, embedded.Vectors, texts);
            Answer<string> written = await files.SaveAsync(order.File, kept, cancellationToken);

            return written.TryGet(out string? place)
                ? Answer.Ok(Saved(place, kept, embedded))
                : Refusals.Unsaved($"The vectors are made and cannot be saved: {written.Error}", "Name a file in a folder this machine can write to.");
        }
        catch (Exception failure) when (Refusals.IsOf(failure, cancellationToken))
        {
            return Refusals.Of(failure);
        }
    }

    private static SavedVectors Saved(string place, VectorFile kept, EmbeddedPictures embedded) => new(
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
