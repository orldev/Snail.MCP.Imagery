using Snail.Imagery.Server.Domain.Cutouts;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>The program that cuts things out of pictures.</summary>
internal interface ICutoutEngine
{
    /// <summary>Its name and version.</summary>
    string Version { get; }

    /// <summary>Writes the files of every silhouette into <paramref name="folder"/>; cancelling stops the program.</summary>
    Task<CutoutResult> CutAsync(CutoutInstructions task, string folder, CancellationToken cancellationToken);
}
