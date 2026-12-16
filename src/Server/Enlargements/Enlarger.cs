using SkiaSharp;
using Snail.Imagery.Server.Engines;
using Snail.Imagery.Server.Line;
using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Enlargements;

/// <summary>Makes the enlargements of the line.</summary>
internal sealed class Enlarger(IEnlargingEngine engine, PictureFolders pictures)
{
    /// <summary>The seed of every enlargement: the same picture always becomes the same larger one.</summary>
    private const int Seed = 1;

    private const string SmallPicture = "small.png";

    /// <summary>Makes one picture larger and takes the result in.</summary>
    /// <remarks>The program is given an upright copy on white: it drops transparency and shows whatever colour lies under it.</remarks>
    public async Task<WorkOutcome> EnlargeAsync(Guid id, EnlargementTask task, KnownModel model, CancellationToken cancellationToken)
    {
        if (pictures.FindSources(id) is not [string source, ..])
            return WorkOutcome.Failed(new ImageryRefusal("The picture of this enlargement is no longer on the server.", "Ask again with the picture.", RefusalTypes.NotFound));

        string folder = pictures.Fresh(id);
        string small = Path.Combine(folder, SmallPicture);

        try
        {
            if (!FittedPhoto.TryWrite(source, new SKSizeI(task.Source.Width, task.Source.Height), small))
                return WorkOutcome.Failed(new ImageryRefusal("The picture cannot be read to its end.", "Send a whole PNG, JPEG or WebP file.", RefusalTypes.Arguments));

            int shortSide = Math.Min(task.Source.Width, task.Source.Height) * task.Request.Scale;
            Enlarged enlarged = await engine.EnlargeAsync(new EnlargeTask(small, model, shortSide, Seed), folder, cancellationToken);

            return enlarged.File is null ? WorkOutcome.Failed(enlarged.Failure!) : Kept(id, model, enlarged.File);
        }
        finally
        {
            File.Delete(small);
        }
    }

    private WorkOutcome Kept(Guid id, KnownModel model, string file)
    {
        DrawnPicture? kept = pictures.Keep(id, number: 1, Seed, file);

        return kept is null
            ? WorkOutcome.Failed(new ImageryRefusal($"{engine.Version} said it made the picture larger, and the result cannot be read.", null, RefusalTypes.Engine))
            : new WorkOutcome { Pictures = [kept], Revision = model.Revision, Engine = engine.Version };
    }
}
