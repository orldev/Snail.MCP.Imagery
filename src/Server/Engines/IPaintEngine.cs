using Snail.Imagery.Server.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Engines;

/// <summary>What an engine is told to draw, every choice already made.</summary>
/// <param name="Prompt">The picture in words.</param>
/// <param name="Model">The model that draws.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Steps">Steps of the model.</param>
/// <param name="Seeds">The seeds, one picture each.</param>
internal sealed record PaintTask(string Prompt, KnownModel Model, int Width, int Height, int Steps, IReadOnlyList<int> Seeds)
{
    /// <summary>The files of the photos to draw from, each as large as the picture; none to draw from words alone.</summary>
    public IReadOnlyList<string> Photos { get; init; } = [];
}

/// <summary>What an engine ended with: a file per seed in their order, or why there are none.</summary>
/// <param name="Files">The files it wrote.</param>
/// <param name="Failure">Why it drew nothing; null when it drew.</param>
internal sealed record Painted(IReadOnlyList<string> Files, ImageryRefusal? Failure = null);

/// <summary>The program that draws.</summary>
internal interface IPaintEngine
{
    /// <summary>Its name and version; null when it is not installed.</summary>
    string? Version { get; }

    /// <summary>Draws into <paramref name="folder"/>; cancelling stops the program and everything it started.</summary>
    Task<Painted> PaintAsync(PaintTask task, string folder, CancellationToken cancellationToken);
}
