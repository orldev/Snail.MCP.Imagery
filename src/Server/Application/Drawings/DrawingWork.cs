using System.Globalization;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Line;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Imagery.Server.Domain.Line;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Application.Drawings;

/// <summary>Makes the drawings of the line.</summary>
internal sealed class DrawingWork(IDrawingEngine engine, IPictureFolders pictures, MemoryRoom memory, IOptions<ServerSettings> settings) : KindOfWork<DrawingTask>
{
    /// <inheritdoc/>
    protected override TimeSpan LimitOf(DrawingTask task) =>
        (task.Photos.Count > 0 ? settings.Value.EditingTimeout : settings.Value.WorkTimeout) * task.Seeds.Count;

    /// <inheritdoc/>
    protected override async Task<WorkOutcome> DoAsync(Guid id, DrawingTask task, KnownModel model, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> sources = pictures.FindSources(id);

        if (sources.Count < task.Photos.Count)
            return WorkOutcome.Failed(new ImageryRefusal("The photos of this drawing are no longer on the server.", "Ask again with the photos.", RefusalTypes.NotFound));

        string folder = pictures.Fresh(id);
        PictureSize size = DrawingSize.Of(task.Request, task.Photos);
        List<string> photos = [.. task.Photos.Select((_, index) => Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"photo-{index + 1}.png")))];

        try
        {
            for (int index = 0; index < photos.Count; index++)
            {
                if (!pictures.TryFit(sources[index], size, photos[index]))
                    return WorkOutcome.Failed(new ImageryRefusal($"Photo {index + 1} cannot be read to its end.", "Send a whole PNG, JPEG or WebP file.", RefusalTypes.Arguments));
            }

            DrawingInstructions told = new(task.Request.Prompt, model, size.Width, size.Height, task.Steps, task.Seeds) { Photos = photos };
            using IDisposable? stay = model.IsMemoryFilling ? await memory.EnterAsync(cancellationToken) : null;
            DrawnFiles drawn = await engine.DrawAsync(told, folder, cancellationToken);

            return drawn.Failure is null ? Kept(id, task, model, drawn) : WorkOutcome.Failed(drawn.Failure);
        }
        finally
        {
            photos.ForEach(pictures.Discard);
        }
    }

    private WorkOutcome Kept(Guid id, DrawingTask task, KnownModel model, DrawnFiles drawn)
    {
        List<DrawnPicture> kept = [.. drawn.Files.Select((file, index) => pictures.Keep(id, index + 1, task.Seeds[index], file)).OfType<DrawnPicture>()];

        return kept.Count == task.Seeds.Count
            ? new WorkOutcome { Pictures = kept, Revision = model.Revision, Engine = engine.Version }
            : WorkOutcome.Failed(new ImageryRefusal($"{engine.Version} said it drew, and {task.Seeds.Count - kept.Count} of its pictures cannot be read.", null, RefusalTypes.Engine));
    }
}
