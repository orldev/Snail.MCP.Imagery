namespace Snail.MCP.Imagery.Domain.Enlargements;

/// <summary>What an enlargement ends with.</summary>
/// <param name="File">The absolute path of the larger picture.</param>
/// <param name="Width">Its width in pixels.</param>
/// <param name="Height">Its height in pixels.</param>
/// <param name="Model">The model that enlarged it.</param>
/// <param name="Engine">The program that ran it and its version.</param>
/// <param name="Seconds">How long the enlarging took, without the waiting.</param>
public sealed record EnlargementResult(string File, int Width, int Height, string Model, string? Engine, double Seconds);
