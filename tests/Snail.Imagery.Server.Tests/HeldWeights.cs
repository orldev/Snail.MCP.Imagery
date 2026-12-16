using System.Collections.Concurrent;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Tests;

/// <summary>Weights that arrive at once, or when the test lets them.</summary>
internal sealed class HeldWeights(ServerFolder folder, bool isHolding = false) : IWeightSource
{
    private readonly SemaphoreSlim _permits = new(0);

    private readonly SemaphoreSlim _removals = new(0);

    /// <summary>The models whose download began, in their order.</summary>
    public ConcurrentQueue<string> Begun { get; } = [];

    /// <summary>The models whose download was stopped.</summary>
    public ConcurrentQueue<string> Stopped { get; } = [];

    /// <summary>The models whose files were deleted.</summary>
    public ConcurrentQueue<string> Deleted { get; } = [];

    /// <summary>Why downloads fail; they do not when null.</summary>
    public ImageryRefusal? Failure { get; set; }

    /// <summary>How much arrives; all of it when null.</summary>
    public long? Bytes { get; set; }

    /// <summary>Whether a removal waits for <see cref="LetRemovalGo"/>.</summary>
    public bool IsHoldingRemovals { get; init; }

    public void LetGo() => _permits.Release();

    public void LetRemovalGo() => _removals.Release();

    public async Task<ImageryRefusal?> DownloadAsync(KnownModel model, CancellationToken cancellationToken)
    {
        Begun.Enqueue(model.Name);

        try
        {
            if (isHolding)
                await _permits.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Stopped.Enqueue(model.Name);

            throw;
        }

        if (Failure is null)
            folder.InstallModel(model, Bytes);

        return Failure;
    }

    public async Task<ImageryRefusal?> RemoveAsync(KnownModel model, CancellationToken cancellationToken)
    {
        if (IsHoldingRemovals)
            await _removals.WaitAsync(cancellationToken);

        Deleted.Enqueue(model.Name);
        folder.RemoveModel(model);

        return null;
    }
}
