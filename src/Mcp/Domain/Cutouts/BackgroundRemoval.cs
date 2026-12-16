namespace Snail.MCP.Imagery.Domain.Cutouts;

/// <summary>What removing a background ends with.</summary>
/// <param name="Cutouts">What was cut out, in the order of the boxes.</param>
/// <param name="EmptyBoxes">The numbers of the boxes nothing was found in.</param>
/// <param name="Width">Width of every file in pixels, the same as the picture's.</param>
/// <param name="Height">Height of every file in pixels, the same as the picture's.</param>
/// <param name="Model">The model that found the outlines.</param>
/// <param name="Engine">The program that ran it and its version.</param>
/// <param name="Seconds">How long the cutting took, without the waiting.</param>
public sealed record BackgroundRemoval(
    IReadOnlyList<SavedCutout> Cutouts,
    IReadOnlyList<int> EmptyBoxes,
    int Width,
    int Height,
    string Model,
    string? Engine,
    double Seconds);
