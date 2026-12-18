using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Domain.Drawings;

/// <summary>What an engine ended with: a file per seed in their order, or why there are none.</summary>
/// <param name="Files">The PNG files it wrote, one per seed in their order.</param>
/// <param name="Failure">Why it drew nothing; null when it drew.</param>
internal sealed record DrawingResult(IReadOnlyList<string> Files, ImageryError? Failure = null);
