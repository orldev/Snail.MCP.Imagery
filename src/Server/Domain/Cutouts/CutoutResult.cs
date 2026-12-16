using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.Imagery.Server.Domain.Cutouts;

/// <summary>What an engine ended with: the silhouettes whose files it wrote, or why there are none.</summary>
/// <param name="Silhouettes">The silhouettes; empty too when the picture shows nothing to cut out.</param>
/// <param name="Failure">Why it did not cut; null when it did.</param>
internal sealed record CutoutResult(IReadOnlyList<Silhouette> Silhouettes, ImageryRefusal? Failure = null);
