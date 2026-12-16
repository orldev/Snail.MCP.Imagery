using System.Collections.Concurrent;
using SkiaSharp;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Drawings;

namespace Snail.Imagery.Server.Tests;

/// <summary>An engine that draws at once, or holds every drawing until the test lets it go.</summary>
internal sealed class HeldDrawingEngine(bool isHolding = false) : IDrawingEngine
{
    private readonly SemaphoreSlim _permits = new(0);

    public string? Version => "held 1.0";

    /// <summary>The prompts in the order they were drawn.</summary>
    public ConcurrentQueue<string> Begun { get; } = [];

    /// <summary>The prompts whose drawing was stopped.</summary>
    public ConcurrentQueue<string> Stopped { get; } = [];

    /// <summary>The photos of the last drawing as they were while it was drawn.</summary>
    public IReadOnlyList<(int Width, int Height, SKColor Corner, SKColor Middle)> Photos { get; private set; } = [];

    /// <summary>What to do instead of drawing; draws when null.</summary>
    public Func<DrawingInstructions, DrawingResult>? Instead { get; set; }

    public void LetGo(int count = 1) => _permits.Release(count);

    public async Task<DrawingResult> DrawAsync(DrawingInstructions task, string folder, CancellationToken cancellationToken)
    {
        Photos = [.. task.Photos.Select(Seen)];
        Begun.Enqueue(task.Prompt);

        try
        {
            if (isHolding)
                await _permits.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Stopped.Enqueue(task.Prompt);

            throw;
        }

        return Instead?.Invoke(task) ?? Drawn(task, folder);
    }

    private static (int Width, int Height, SKColor Corner, SKColor Middle) Seen(string photo)
    {
        using SKBitmap bitmap = SKBitmap.Decode(photo);

        return (bitmap.Width, bitmap.Height, bitmap.GetPixel(0, 0), bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2));
    }

    private static DrawingResult Drawn(DrawingInstructions task, string folder)
    {
        List<string> files = [.. task.Seeds.Select(seed => Path.Combine(folder, $"s{seed}.png"))];

        foreach (string file in files)
            ServerFolder.WritePicture(file, task.Width, task.Height);

        return new DrawingResult(files);
    }
}
