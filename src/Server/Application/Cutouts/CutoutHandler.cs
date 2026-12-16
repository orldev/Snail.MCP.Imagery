using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Cutouts;

/// <summary>Makes the cutouts of the queue.</summary>
internal sealed class CutoutHandler(ICutoutEngine engine, IPictureFolders pictures, IModelStorage storage, IOptions<ServerSettings> settings) : WorkHandler<CutoutTask>
{
    /// <inheritdoc/>
    protected override TimeSpan LimitOf(CutoutTask task) => settings.Value.WorkTimeout;

    /// <inheritdoc/>
    protected override async Task<WorkResult> DoAsync(Guid id, CutoutTask task, KnownModel model, CancellationToken cancellationToken)
    {
        if (pictures.FindSources(id) is not [string source, ..])
            return WorkResult.Failed(new ImageryRefusal("The picture of this cutout is no longer on the server.", "Ask again with the picture.", RefusalTypes.NotFound));

        CutoutInstructions told = new(source, model.Purpose, storage.FilesOf(model), task.Request.Boxes);
        CutoutResult pieces = await engine.CutAsync(told, pictures.Fresh(id), cancellationToken);

        return pieces.Failure is null
            ? new WorkResult { Silhouettes = pieces.Silhouettes, Revision = model.Revision, Engine = engine.Version }
            : WorkResult.Failed(pieces.Failure);
    }
}
