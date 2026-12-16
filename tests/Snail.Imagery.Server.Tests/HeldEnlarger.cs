using System.Collections.Concurrent;
using SkiaSharp;
using Snail.Imagery.Server.Engines;

namespace Snail.Imagery.Server.Tests;

/// <summary>An engine that makes a picture larger at once, or holds every one until the test lets it go.</summary>
internal sealed class HeldEnlarger(bool isHolding = false) : IEnlargingEngine
{
    private readonly SemaphoreSlim _permits = new(0);

    public string Version => "held 1.0";

    /// <summary>What it was told, in its order.</summary>
    public ConcurrentQueue<EnlargeTask> Begun { get; } = [];

    /// <summary>What it was stopped in.</summary>
    public ConcurrentQueue<EnlargeTask> Stopped { get; } = [];

    /// <summary>The last picture as it was while it was made larger: its size and its first pixel.</summary>
    public (int Width, int Height, SKColor Corner) Seen { get; private set; }

    /// <summary>What to answer instead of a larger picture.</summary>
    public Enlarged? Instead { get; set; }

    public void LetGo() => _permits.Release();

    public async Task<Enlarged> EnlargeAsync(EnlargeTask task, string folder, CancellationToken cancellationToken)
    {
        using (SKBitmap small = SKBitmap.Decode(task.Picture))
            Seen = (small.Width, small.Height, small.GetPixel(0, 0));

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

        string file = Path.Combine(folder, "larger.png");
        int scale = task.ShortSide / Math.Min(Seen.Width, Seen.Height);
        ServerFolder.WritePicture(file, Seen.Width * scale, Seen.Height * scale);

        return Instead ?? new Enlarged(file);
    }
}
