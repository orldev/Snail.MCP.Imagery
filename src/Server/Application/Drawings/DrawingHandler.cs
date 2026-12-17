using System.Globalization;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Application.Drawings;

/// <summary>Makes the drawings of the queue.</summary>
internal sealed class DrawingHandler(IDrawingEngine engine, IPictureFolders pictures, MemoryGate gate, IOptions<ServerSettings> settings) : WorkHandler<DrawingTask>
{
    /// <inheritdoc/>
    protected override TimeSpan LimitOf(DrawingTask task) =>
        (task.Photos.Count > 0 ? settings.Value.EditingTimeout : settings.Value.WorkTimeout) * task.Seeds.Count;

    /// <inheritdoc/>
    protected override async Task<WorkResult> DoAsync(Guid id, DrawingTask task, KnownModel model, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> sources = pictures.FindSources(id);

        if (sources.Count < task.Photos.Count)
            return WorkResult.Failed(new ImageryRefusal("The photos of this drawing are no longer on the server.", "Ask again with the photos.", RefusalTypes.NotFound));

        string folder = pictures.Fresh(id);
        PictureSize size = DrawingSize.Of(task.Request, task.Photos);
        List<string> photos = [.. task.Photos.Select((_, index) => Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"photo-{index + 1}.png")))];

        try
        {
            for (int index = 0; index < photos.Count; index++)
            {
                if (!pictures.TryFit(sources[index], size, photos[index]))
                    return WorkResult.Failed(new ImageryRefusal($"Photo {index + 1} cannot be read to its end.", "Send a whole PNG, JPEG or WebP file.", RefusalTypes.Arguments));
            }

            DrawingInstructions told = new(task.Request.Prompt, model, size.Width, size.Height, task.Steps, task.Seeds) { Photos = photos };
            using IDisposable? stay = model.IsMemoryFilling ? await gate.EnterAsync(cancellationToken) : null;
            DrawingResult drawn = await engine.DrawAsync(told, folder, cancellationToken);

            return drawn.Failure is null ? Kept(id, task, model, drawn) : WorkResult.Failed(drawn.Failure);
        }
        finally
        {
            photos.ForEach(pictures.Discard);
        }
    }

    private WorkResult Kept(Guid id, DrawingTask task, KnownModel model, DrawingResult drawn)
    {
        List<DrawnPicture> kept = [.. drawn.Files.Select((file, index) => pictures.Keep(id, index + 1, task.Seeds[index], file, new PictureMark(id, index + 1))).OfType<DrawnPicture>()];

        return kept.Count == task.Seeds.Count
            ? new WorkResult { Pictures = kept, Revision = model.Revision, Engine = engine.Version }
            : WorkResult.Failed(new ImageryRefusal($"{engine.Version} said it drew, and {task.Seeds.Count - kept.Count} of its pictures cannot be read.", null, RefusalTypes.Engine));
    }
}
