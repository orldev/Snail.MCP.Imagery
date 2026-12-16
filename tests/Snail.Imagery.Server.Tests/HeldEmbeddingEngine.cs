using System.Collections.Concurrent;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Embeddings;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.Imagery.Server.Tests;

/// <summary>An engine that answers every picture and text with one vector at once, or holds every batch until the test lets it go.</summary>
internal sealed class HeldEmbeddingEngine(bool isHolding = false) : IEmbeddingEngine
{
    private readonly SemaphoreSlim _permits = new(0);

    public string Version => "held 1.0";

    /// <summary>What it was told, in its order.</summary>
    public ConcurrentQueue<EmbeddingInstructions> Begun { get; } = [];

    /// <summary>What it was stopped in.</summary>
    public ConcurrentQueue<EmbeddingInstructions> Stopped { get; } = [];

    /// <summary>What to answer instead of vectors.</summary>
    public EmbeddingResult? Instead { get; set; }

    public void LetGo() => _permits.Release();

    /// <summary>The texts it was told, in their order.</summary>
    public ConcurrentQueue<TextEmbeddingInstructions> BegunTexts { get; } = [];

    public Task<EmbeddingResult> EmbedTextAsync(TextEmbeddingInstructions task, CancellationToken cancellationToken)
    {
        BegunTexts.Enqueue(task);

        return Task.FromResult(Instead ?? new EmbeddingResult([.. task.Texts.Select((_, index) => new Embedding { Number = index + 1, Vector = new float[] { 0, 1 } })]));
    }

    public async Task<EmbeddingResult> EmbedAsync(EmbeddingInstructions task, CancellationToken cancellationToken)
    {
        Begun.Enqueue(task);

        try
        {
            if (isHolding)
                await _permits.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Stopped.Enqueue(task);

            throw;
        }

        return Instead ?? new EmbeddingResult([.. task.Pictures.Select(picture => new Embedding { Number = picture.Number, Vector = new float[] { 1, 0 } })]);
    }
}
