namespace Snail.MCP.Imagery.Domain.Cutouts;

/// <summary>A thing cut out of a picture and saved on this machine.</summary>
/// <param name="File">The absolute path of the thing on transparency.</param>
/// <param name="Mask">The absolute path of its mask; null when none was asked for.</param>
/// <param name="Box">The number of its box, from 1; null for the subject of the picture.</param>
/// <param name="Coverage">The share of its box it fills, or of the whole picture when there was no box.</param>
/// <param name="Sureness">How sure the model is of the outline, from 0 to 1; null when the model does not say.</param>
public sealed record SavedCutout(string File, string? Mask, int? Box, double Coverage, double? Sureness);
