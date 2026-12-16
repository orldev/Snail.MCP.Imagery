using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Domain;

/// <summary>The state of this server and of the Imagery server behind it.</summary>
/// <param name="Address">The address of the Imagery server; null when none is set.</param>
/// <param name="Imagery">What it says of itself; null when it did not answer.</param>
/// <param name="Problem">What stands in the way and what to do about it; null when nothing does.</param>
public sealed record Diagnosis(string? Address, ImageryStatus? Imagery, string? Problem);
