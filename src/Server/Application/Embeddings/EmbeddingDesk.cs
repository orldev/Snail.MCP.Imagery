using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Embeddings;
using Snail.Imagery.Server.Domain.Line;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.Imagery.Server.Application.Embeddings;

/// <summary>Where a batch of pictures or texts is turned into vectors while its client waits, past the line of work and one batch at a time.</summary>
internal sealed class EmbeddingDesk(IEmbeddingEngine engine, IModelShelf shelf, IModelBook book, MemoryRoom memory, TimeProvider time)
{
    /// <summary>How long a batch may be computed.</summary>
    /// <remarks>With the wait for the memory before it, it ends within the 100 seconds a client gives one call. A batch of 64 small pictures takes two.</remarks>
    private static readonly TimeSpan LongestBatch = TimeSpan.FromSeconds(40);

    /// <summary>The vectors of a batch; a picture the server does not take gets its own refusal, and the others their vectors.</summary>
    public Task<Embedded> EmbedAsync(string client, KnownModel model, IReadOnlyList<ArrivedPicture> pictures, CancellationToken cancellationToken) =>
        AnswerAsync(client, model, token => EmbeddedAsync(model, pictures, token), cancellationToken);

    /// <summary>The vectors of texts, which compare with those of pictures by the same model.</summary>
    public Task<Embedded> EmbedTextAsync(string client, KnownModel model, IReadOnlyList<string> texts, CancellationToken cancellationToken) =>
        AnswerAsync(client, model, token => engine.EmbedTextAsync(InstructionsOf(model, texts), token), cancellationToken);

    private async Task<Embedded> AnswerAsync(string client, KnownModel model, Func<CancellationToken, Task<EmbeddedBatch>> embed, CancellationToken cancellationToken)
    {
        if (!shelf.IsInstalled(model))
            return new Embedded(null, Refusals.NotInstalled(model.Name));

        using IDisposable? stay = await memory.TryEnterAsync(ImageryLimits.MostWait, cancellationToken);

        if (stay is null)
            return new Embedded(null, Refusals.Busy);

        if (!shelf.IsInstalled(model))
            return new Embedded(null, Refusals.NotInstalled(model.Name));

        EmbeddedBatch made = await InTimeAsync(embed, cancellationToken);

        if (made.Failure is not null)
            return new Embedded(null, made.Failure);

        book.RecordUse(new ModelUse(model.Name, client, time.GetUtcNow()));

        return new Embedded(ReportOf(model, made));
    }

    private async Task<EmbeddedBatch> EmbeddedAsync(KnownModel model, IReadOnlyList<ArrivedPicture> pictures, CancellationToken cancellationToken)
    {
        IReadOnlyList<NumberedPicture> taken = [.. pictures.Where(picture => picture.Problem is null).Select(picture => new NumberedPicture(picture.Number, picture.File))];
        IEnumerable<Embedding> refused = pictures.Where(picture => picture.Problem is not null).Select(picture => new Embedding { Number = picture.Number, Failure = picture.Problem });

        EmbeddedBatch made = taken.Count == 0
            ? new EmbeddedBatch([])
            : await engine.EmbedAsync(new EmbeddingInstructions(shelf.FilesOf(model)[0], taken), cancellationToken);

        return made with { Embeddings = [.. made.Embeddings.Concat(refused).OrderBy(embedding => embedding.Number)] };
    }

    /// <remarks>The files stand in the catalog as the network for pictures, the one for words and the vocabulary of that one.</remarks>
    private TextInstructions InstructionsOf(KnownModel model, IReadOnlyList<string> texts)
    {
        IReadOnlyList<string> files = shelf.FilesOf(model);

        return new TextInstructions(files[1], files[2], texts);
    }

    private async Task<EmbeddedBatch> InTimeAsync(Func<CancellationToken, Task<EmbeddedBatch>> embed, CancellationToken cancellationToken)
    {
        using CancellationTokenSource limit = new(LongestBatch, time);
        using CancellationTokenSource either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken);

        try
        {
            return await embed(either.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new EmbeddedBatch([], new ImageryRefusal($"The batch took longer than {LongestBatch}.", "Send less at once, or smaller pictures.", RefusalTypes.Timeout));
        }
    }

    private EmbeddingReport ReportOf(KnownModel model, EmbeddedBatch made) =>
        new()
        {
            Model = model.Name,
            Revision = model.Revision,
            Engine = engine.Version,
            Dimensions = model.Dimensions!.Value,
            Embeddings = made.Embeddings
        };
}
