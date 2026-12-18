using Snail.Imagery.Server.Domain.Queue;

namespace Snail.Imagery.Server.Application.Queue;

/// <summary>The work being done now.</summary>
internal sealed class RunningWork(Work work) : IDisposable
{
    private readonly CancellationTokenSource _stop = new();

    /// <summary>What the worker does, with its client and the model it needs.</summary>
    public Work Work { get; } = work;

    /// <summary>Cancelled when the worker is to let go of it before its end.</summary>
    public CancellationToken Stopped => _stop.Token;

    /// <summary>Whether its client removed it.</summary>
    public bool IsRemoved { get; private set; }

    /// <summary>Whether it goes back into the queue for work somebody waits for.</summary>
    public bool IsGivingWay { get; private set; }

    /// <summary>Tells the worker nobody wants it any more.</summary>
    public void Remove()
    {
        IsRemoved = true;
        _stop.Cancel();
    }

    /// <summary>Tells the worker to take up urgent work and come back to this one later.</summary>
    public void GiveWay()
    {
        IsGivingWay = true;
        _stop.Cancel();
    }

    /// <inheritdoc/>
    public void Dispose() => _stop.Dispose();
}
