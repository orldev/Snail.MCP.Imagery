using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Domain.Enlargements;

/// <summary>What an engine ended with: the larger picture, or why there is none.</summary>
/// <param name="File">The file it wrote; null when it failed.</param>
/// <param name="Failure">Why it made nothing; null when it did.</param>
internal sealed record EnlargementResult(string? File, ImageryRefusal? Failure = null);
