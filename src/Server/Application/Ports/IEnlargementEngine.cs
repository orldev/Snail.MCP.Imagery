using Snail.Imagery.Server.Domain.Enlargements;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>The program that makes pictures larger.</summary>
internal interface IEnlargementEngine
{
    /// <summary>Its name and version; null when it is not installed.</summary>
    string? Version { get; }

    /// <summary>Writes the larger picture into <paramref name="folder"/>; cancelling stops the program and everything it started.</summary>
    Task<EnlargementResult> EnlargeAsync(EnlargementInstructions task, string folder, CancellationToken cancellationToken);
}
