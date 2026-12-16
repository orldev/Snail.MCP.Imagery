using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Line;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Line;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Cutouts;

/// <summary>Makes the cutouts of the line.</summary>
internal sealed class CutoutWork(ICutoutEngine engine, IPictureFolders pictures, IModelShelf shelf, IOptions<ServerSettings> settings) : KindOfWork<CutoutTask>
{
    /// <inheritdoc/>
    protected override TimeSpan LimitOf(CutoutTask task) => settings.Value.WorkTimeout;

    /// <inheritdoc/>
    protected override async Task<WorkOutcome> DoAsync(Guid id, CutoutTask task, KnownModel model, CancellationToken cancellationToken)
    {
        if (pictures.FindSources(id) is not [string source, ..])
            return WorkOutcome.Failed(new ImageryRefusal("The picture of this cutout is no longer on the server.", "Ask again with the picture.", RefusalTypes.NotFound));

        CutoutInstructions told = new(source, model.Purpose, shelf.FilesOf(model), task.Request.Boxes);
        CutPieces pieces = await engine.CutAsync(told, pictures.Fresh(id), cancellationToken);

        return pieces.Failure is null
            ? new WorkOutcome { Silhouettes = pieces.Silhouettes, Revision = model.Revision, Engine = engine.Version }
            : WorkOutcome.Failed(pieces.Failure);
    }
}
