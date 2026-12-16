namespace Snail.Imagery.Server.Application;

/// <summary>The memory of this Mac, which a model that takes all of it and a batch of embeddings share in turns.</summary>
/// <remarks>
/// Embeddings do not stand in the queue of work: a batch takes two seconds, and a drawing before it minutes. But drawing
/// from photos peaks at 63 GB of 64 (16.12.2026), so a batch beside it would push the Mac into swap. Whoever waits longest
/// goes first, so a batch gets its turn between two such drawings however many of them wait.
/// </remarks>
internal sealed class MemoryGate(TimeProvider time) : IDisposable
{
    private readonly SemaphoreSlim _room = new(1, 1);

    /// <summary>Waits for the room; disposing of the answer leaves it.</summary>
    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        await _room.WaitAsync(cancellationToken);

        return new Stay(_room);
    }

    /// <summary>The same for no longer than <paramref name="wait"/>; null when the room is still taken then.</summary>
    public async Task<IDisposable?> TryEnterAsync(TimeSpan wait, CancellationToken cancellationToken)
    {
        using CancellationTokenSource limit = new(wait, time);
        using CancellationTokenSource either = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken);

        try
        {
            return await EnterAsync(either.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _room.Dispose();

    private sealed class Stay(SemaphoreSlim room) : IDisposable
    {
        public void Dispose() => room.Release();
    }
}
