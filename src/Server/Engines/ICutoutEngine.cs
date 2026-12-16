using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Engines;

/// <summary>What an engine is told to cut out.</summary>
/// <param name="Source">The file of the picture.</param>
/// <param name="Purpose">What the model is for: the subject, or boxes.</param>
/// <param name="Networks">The files of the model, in the order of the catalog.</param>
/// <param name="Boxes">The boxes; empty for the subject.</param>
internal sealed record CutTask(string Source, ModelPurpose Purpose, IReadOnlyList<string> Networks, IReadOnlyList<PictureBox> Boxes);

/// <summary>What an engine ended with: the silhouettes whose files it wrote, or why there are none.</summary>
/// <param name="Silhouettes">The silhouettes; empty too when the picture shows nothing to cut out.</param>
/// <param name="Failure">Why it did not cut; null when it did.</param>
internal sealed record CutPieces(IReadOnlyList<Silhouette> Silhouettes, ImageryRefusal? Failure = null);

/// <summary>The program that cuts things out of pictures.</summary>
internal interface ICutoutEngine
{
    /// <summary>Its name and version.</summary>
    string Version { get; }

    /// <summary>Writes the files of every silhouette into <paramref name="folder"/>; cancelling stops the program.</summary>
    Task<CutPieces> CutAsync(CutTask task, string folder, CancellationToken cancellationToken);
}
