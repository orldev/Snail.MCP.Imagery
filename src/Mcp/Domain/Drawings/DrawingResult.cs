namespace Snail.MCP.Imagery.Domain.Drawings;

/// <summary>What a generation ends with.</summary>
/// <param name="Pictures">The pictures.</param>
/// <param name="Model">The model that drew them.</param>
/// <param name="Steps">Its steps.</param>
/// <param name="Engine">The program that drew them and its version.</param>
/// <param name="Seconds">How long the drawing took, without the waiting.</param>
public sealed record DrawingResult(IReadOnlyList<SavedPicture> Pictures, string Model, int Steps, string? Engine, double Seconds);
