using Snail.Imagery.Server.Domain.Pictures;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.Imagery.Server.Domain.Cutouts;

/// <summary>A cutout to make.</summary>
/// <param name="Request">The request as it came.</param>
/// <param name="Source">The picture it came with.</param>
internal sealed record CutoutTask(CutoutRequest Request, SourcePicture Source) : WorkTask
{
    /// <inheritdoc/>
    public override Urgency Urgency => Request.Urgency;

    /// <inheritdoc/>
    public override bool IsAskedLike(WorkTask other) =>
        other is CutoutTask cutout
        && Source == cutout.Source
        && Request.Boxes.SequenceEqual(cutout.Request.Boxes)
        && Request with { Boxes = cutout.Request.Boxes } == cutout.Request;
}
