using Snail.Imagery.Server.Domain.Pictures;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Domain.Drawings;

/// <summary>A drawing to make.</summary>
/// <param name="Request">The request as it came.</param>
/// <param name="Steps">Steps of the model.</param>
/// <param name="Seeds">The seeds, the one the server picked among them.</param>
internal sealed record DrawingTask(DrawingRequest Request, int Steps, IReadOnlyList<int> Seeds) : WorkTask
{
    /// <summary>The photos it begins with, in their order; none when it is drawn from words alone.</summary>
    /// <remarks>Set and not a parameter: the queue of an earlier server holds drawings that do not have it.</remarks>
    public IReadOnlyList<SourcePicture> Photos { get; set; } = [];

    /// <inheritdoc/>
    public override Urgency Urgency => Request.Urgency;

    /// <summary>The drawing <paramref name="request"/> asks for, what it leaves open chosen.</summary>
    public static DrawingTask Of(DrawingRequest request, IReadOnlyList<SourcePicture> photos, int usualSteps)
    {
        int steps = request.Steps ?? usualSteps;
        IReadOnlyList<int> seeds = request.Seeds.Count > 0 ? request.Seeds : [Random.Shared.Next()];

        return new DrawingTask(request, steps, seeds) { Photos = photos };
    }

    /// <inheritdoc/>
    public override bool IsAskedLike(WorkTask other) =>
        other is DrawingTask drawing
        && Photos.SequenceEqual(drawing.Photos)
        && Request.Seeds.SequenceEqual(drawing.Request.Seeds)
        && Request with { Seeds = drawing.Request.Seeds } == drawing.Request;

    /// <inheritdoc/>
    public override bool TakesMinutes() => Photos.Count > 0;
}
