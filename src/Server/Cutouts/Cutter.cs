using Snail.Imagery.Server.Engines;
using Snail.Imagery.Server.Line;
using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Cutouts;

/// <summary>Makes the cutouts of the line.</summary>
internal sealed class Cutter(ICutoutEngine engine, PictureFolders pictures, ModelShelf shelf)
{
    /// <summary>Cuts one cutout into the files of its silhouettes.</summary>
    public async Task<WorkOutcome> CutAsync(Guid id, CutoutTask task, KnownModel model, CancellationToken cancellationToken)
    {
        if (pictures.FindSources(id) is not [string source, ..])
            return WorkOutcome.Failed(new ImageryRefusal("The picture of this cutout is no longer on the server.", "Ask again with the picture.", RefusalTypes.NotFound));

        CutTask told = new(source, model.Purpose, shelf.FilesOf(model), task.Request.Boxes);
        CutPieces pieces = await engine.CutAsync(told, pictures.Fresh(id), cancellationToken);

        return pieces.Failure is null
            ? new WorkOutcome { Silhouettes = pieces.Silhouettes, Revision = model.Revision, Engine = engine.Version }
            : WorkOutcome.Failed(pieces.Failure);
    }
}
