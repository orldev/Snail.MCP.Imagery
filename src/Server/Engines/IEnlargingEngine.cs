using Snail.Imagery.Server.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Engines;

/// <summary>What an engine is told to make larger, every choice already made.</summary>
/// <param name="Picture">The file of the picture, upright and without transparency.</param>
/// <param name="Model">The model that does it.</param>
/// <param name="ShortSide">The shorter side of the larger picture in pixels; the other follows the shape.</param>
/// <param name="Seed">The seed of what the model makes up.</param>
internal sealed record EnlargeTask(string Picture, KnownModel Model, int ShortSide, int Seed);

/// <summary>What an engine ended with: the larger picture, or why there is none.</summary>
/// <param name="File">The file it wrote; null when it failed.</param>
/// <param name="Failure">Why it made nothing; null when it did.</param>
internal sealed record Enlarged(string? File, ImageryRefusal? Failure = null);

/// <summary>The program that makes pictures larger.</summary>
internal interface IEnlargingEngine
{
    /// <summary>Its name and version; null when it is not installed.</summary>
    string? Version { get; }

    /// <summary>Writes the larger picture into <paramref name="folder"/>; cancelling stops the program and everything it started.</summary>
    Task<Enlarged> EnlargeAsync(EnlargeTask task, string folder, CancellationToken cancellationToken);
}
