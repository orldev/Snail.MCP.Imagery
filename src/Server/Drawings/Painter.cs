using System.Globalization;
using SkiaSharp;
using Snail.Imagery.Server.Engines;
using Snail.Imagery.Server.Line;
using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Drawings;

/// <summary>Makes the drawings of the line.</summary>
internal sealed class Painter(IPaintEngine engine, PictureFolders pictures)
{
    /// <summary>Draws one drawing and takes its pictures in.</summary>
    public async Task<WorkOutcome> DrawAsync(Guid id, DrawingTask task, KnownModel model, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> sources = pictures.FindSources(id);

        if (sources.Count < task.Photos.Count)
            return WorkOutcome.Failed(new ImageryRefusal("The photos of this drawing are no longer on the server.", "Ask again with the photos.", RefusalTypes.NotFound));

        string folder = pictures.Fresh(id);
        SKSizeI size = DrawingSize.Of(task.Request, task.Photos);
        List<string> photos = [.. task.Photos.Select((_, index) => Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"photo-{index + 1}.png")))];

        try
        {
            for (int index = 0; index < photos.Count; index++)
            {
                if (!FittedPhoto.TryWrite(sources[index], size, photos[index]))
                    return WorkOutcome.Failed(new ImageryRefusal($"Photo {index + 1} cannot be read to its end.", "Send a whole PNG, JPEG or WebP file.", RefusalTypes.Arguments));
            }

            PaintTask told = new(task.Request.Prompt, model, size.Width, size.Height, task.Steps, task.Seeds) { Photos = photos };
            Painted painted = await engine.PaintAsync(told, folder, cancellationToken);

            return painted.Failure is null ? Kept(id, task, model, painted) : WorkOutcome.Failed(painted.Failure);
        }
        finally
        {
            photos.ForEach(File.Delete);
        }
    }

    private WorkOutcome Kept(Guid id, DrawingTask task, KnownModel model, Painted painted)
    {
        List<DrawnPicture> kept = [.. painted.Files.Select((file, index) => pictures.Keep(id, index + 1, task.Seeds[index], file)).OfType<DrawnPicture>()];

        return kept.Count == task.Seeds.Count
            ? new WorkOutcome { Pictures = kept, Revision = model.Revision, Engine = engine.Version }
            : WorkOutcome.Failed(new ImageryRefusal($"{engine.Version} said it drew, and {task.Seeds.Count - kept.Count} of its pictures cannot be read.", null, RefusalTypes.Engine));
    }
}
