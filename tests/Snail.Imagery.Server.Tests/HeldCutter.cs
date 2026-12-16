using System.Collections.Concurrent;
using Snail.Imagery.Server.Engines;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.Imagery.Server.Tests;

/// <summary>A cutter that finds one thing at once, or holds every cutout until the test lets it go.</summary>
internal sealed class HeldCutter(bool isHolding = false) : ICutoutEngine
{
    private readonly SemaphoreSlim _permits = new(0);

    public string Version => "held 1.0";

    /// <summary>What it was told, in its order.</summary>
    public ConcurrentQueue<CutTask> Begun { get; } = [];

    /// <summary>What it was stopped in.</summary>
    public ConcurrentQueue<CutTask> Stopped { get; } = [];

    /// <summary>What to answer instead of one silhouette.</summary>
    public CutPieces? Instead { get; set; }

    public void LetGo() => _permits.Release();

    public async Task<CutPieces> CutAsync(CutTask task, string folder, CancellationToken cancellationToken)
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

        ServerFolder.WritePicture(Path.Combine(folder, "1.png"), 16, 16);

        return Instead ?? new CutPieces([new Silhouette(1, 0.5, null)]);
    }
}
