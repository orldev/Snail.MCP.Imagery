using Snail.Imagery.Server.Domain.Models;

namespace Snail.Imagery.Server.Domain.Drawings;

/// <summary>What an engine is told to draw, every choice already made.</summary>
/// <param name="Prompt">The picture in words.</param>
/// <param name="Model">The model that draws.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Steps">Steps of the model.</param>
/// <param name="Seeds">The seeds, one picture each.</param>
internal sealed record DrawingInstructions(string Prompt, KnownModel Model, int Width, int Height, int Steps, IReadOnlyList<int> Seeds)
{
    /// <summary>The files of the photos to draw from, each as large as the picture; none to draw from words alone.</summary>
    public IReadOnlyList<string> Photos { get; init; } = [];
}
