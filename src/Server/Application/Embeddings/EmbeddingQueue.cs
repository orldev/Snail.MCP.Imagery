using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Embeddings;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.Imagery.Server.Application.Embeddings;

/// <summary>Where a batch of pictures or texts is turned into vectors while its client waits, past the queue of work and one batch at a time.</summary>
internal sealed class EmbeddingQueue(IEmbeddingEngine engine, IModelStorage storage, IModelUsageStore usage, MemoryGate gate, TimeProvider time)
{
    /// <summary>How long a batch may be computed.</summary>
    /// <remarks>With the wait for the memory before it, it ends within the 100 seconds a client gives one call. A batch of 64 small pictures takes two.</remarks>
    private static readonly TimeSpan LongestBatch = TimeSpan.FromSeconds(40);

    /// <summary>The vectors of a batch; a picture the server does not take gets its own refusal, and the others their vectors.</summary>
    public Task<EmbeddingAnswer> EmbedAsync(string client, KnownModel model, IReadOnlyList<ArrivedPicture> pictures, CancellationToken cancellationToken) =>
        AnswerAsync(client, model, token => EmbeddedAsync(model, pictures, token), cancellationToken);

    /// <summary>The vectors of texts, which compare with those of pictures by the same model.</summary>
    public Task<EmbeddingAnswer> EmbedTextAsync(string client, KnownModel model, IReadOnlyList<string> texts, CancellationToken cancellationToken) =>
        AnswerAsync(client, model, token => engine.EmbedTextAsync(InstructionsOf(model, texts), token), cancellationToken);

    private async Task<EmbeddingAnswer> AnswerAsync(string client, KnownModel model, Func<CancellationToken, Task<EmbeddingResult>> embed, CancellationToken cancellationToken)
    {
        if (!storage.IsInstalled(model))
            return new EmbeddingAnswer(null, Refusals.NotInstalled(model.Name));

        using IDisposable? stay = await gate.TryEnterAsync(ImageryLimits.MaxWait, cancellationToken);

        if (stay is null)
            return new EmbeddingAnswer(null, Refusals.Busy);

        if (!storage.IsInstalled(model))
            return new EmbeddingAnswer(null, Refusals.NotInstalled(model.Name));

        EmbeddingResult made = await InTimeAsync(embed, cancellationToken);

        if (made.Failure is not null)
            return new EmbeddingAnswer(null, made.Failure);

        usage.RecordUse(new ModelUse(model.Name, client, time.GetUtcNow()));

        return new EmbeddingAnswer(ReportOf(model, made));
    }

    private async Task<EmbeddingResult> EmbeddedAsync(KnownModel model, IReadOnlyList<ArrivedPicture> pictures, CancellationToken cancellationToken)
    {
        IReadOnlyList<NumberedPicture> taken = [.. pictures.Where(picture => picture.Problem is null).Select(picture => new NumberedPicture(picture.Number, picture.File))];
        IEnumerable<Embedding> refused = pictures.Where(picture => picture.Problem is not null).Select(picture => new Embedding { Number = picture.Number, Failure = picture.Problem });

        EmbeddingResult made = taken.Count == 0
            ? new EmbeddingResult([])
            : await engine.EmbedAsync(new EmbeddingInstructions(storage.FilesOf(model)[0], taken), cancellationToken);

        return made with { Embeddings = [.. made.Embeddings.Concat(refused).OrderBy(embedding => embedding.Number)] };
    }

    /// <remarks>The files stand in the catalog as the network for pictures, the one for words and the vocabulary of that one.</remarks>
    private TextEmbeddingInstructions InstructionsOf(KnownModel model, IReadOnlyList<string> texts)
    {
        IReadOnlyList<string> files = storage.FilesOf(model);

        return new TextEmbeddingInstructions(files[1], files[2], texts);
    }

    private async Task<EmbeddingResult> InTimeAsync(Func<CancellationToken, Task<EmbeddingResult>> embed, CancellationToken cancellationToken)
    {
        using CancellationTokenSource limit = new(LongestBatch, time);
        using CancellationTokenSource either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken);

        try
        {
            return await embed(either.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new EmbeddingResult([], new ImageryRefusal($"The batch took longer than {LongestBatch}.", "Send less at once, or smaller pictures.", RefusalTypes.Timeout));
        }
    }

    private EmbeddingReport ReportOf(KnownModel model, EmbeddingResult made) =>
        new()
        {
            Model = model.Name,
            Revision = model.Revision,
            Engine = engine.Version,
            Dimensions = model.Dimensions!.Value,
            Embeddings = made.Embeddings
        };
}
