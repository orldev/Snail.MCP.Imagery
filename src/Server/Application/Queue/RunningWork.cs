using Snail.Imagery.Server.Domain.Queue;

namespace Snail.Imagery.Server.Application.Queue;

/// <summary>The work being done now.</summary>
internal sealed class RunningWork(Work work) : IDisposable
{
    private readonly CancellationTokenSource _removal = new();

    /// <summary>The work.</summary>
    public Work Work { get; } = work;

    /// <summary>Cancelled when its client removes it.</summary>
    public CancellationToken Removed => _removal.Token;

    /// <summary>Whether its client removed it.</summary>
    public bool IsRemoved => _removal.IsCancellationRequested;

    /// <summary>Tells the worker nobody wants it any more.</summary>
    public void Remove() => _removal.Cancel();

    /// <inheritdoc/>
    public void Dispose() => _removal.Dispose();
}
