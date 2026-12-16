using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Enlargements;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Application.Enlargements;

/// <summary>Makes the enlargements of the queue.</summary>
internal sealed class EnlargementHandler(IEnlargementEngine engine, IPictureFolders pictures, IOptions<ServerSettings> settings) : WorkHandler<EnlargementTask>
{
    /// <summary>The seed of every enlargement: the same picture always becomes the same larger one.</summary>
    private const int Seed = 1;

    private const string SmallPicture = "small.png";

    /// <inheritdoc/>
    protected override TimeSpan LimitOf(EnlargementTask task) => settings.Value.WorkTimeout;

    /// <inheritdoc/>
    /// <remarks>The program is given an upright copy on white: it drops transparency and shows whatever colour lies under it.</remarks>
    protected override async Task<WorkResult> DoAsync(Guid id, EnlargementTask task, KnownModel model, CancellationToken cancellationToken)
    {
        if (pictures.FindSources(id) is not [string source, ..])
            return WorkResult.Failed(new ImageryRefusal("The picture of this enlargement is no longer on the server.", "Ask again with the picture.", RefusalTypes.NotFound));

        string folder = pictures.Fresh(id);
        string small = Path.Combine(folder, SmallPicture);

        try
        {
            if (!pictures.TryFit(source, new PictureSize(task.Source.Width, task.Source.Height), small))
                return WorkResult.Failed(new ImageryRefusal("The picture cannot be read to its end.", "Send a whole PNG, JPEG or WebP file.", RefusalTypes.Arguments));

            int shortSide = Math.Min(task.Source.Width, task.Source.Height) * task.Request.Scale;
            EnlargementResult enlarged = await engine.EnlargeAsync(new EnlargementInstructions(small, model, shortSide, Seed), folder, cancellationToken);

            return enlarged.File is null ? WorkResult.Failed(enlarged.Failure!) : Kept(id, model, enlarged.File);
        }
        finally
        {
            pictures.Discard(small);
        }
    }

    private WorkResult Kept(Guid id, KnownModel model, string file)
    {
        DrawnPicture? kept = pictures.Keep(id, number: 1, Seed, file);

        return kept is null
            ? WorkResult.Failed(new ImageryRefusal($"{engine.Version} said it made the picture larger, and the result cannot be read.", null, RefusalTypes.Engine))
            : new WorkResult { Pictures = [kept], Revision = model.Revision, Engine = engine.Version };
    }
}
