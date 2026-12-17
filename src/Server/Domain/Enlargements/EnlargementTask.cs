using Snail.Imagery.Server.Domain.Pictures;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.Imagery.Server.Domain.Enlargements;

/// <summary>A picture to make larger.</summary>
/// <param name="Request">The request as it came.</param>
/// <param name="Source">The picture it came with.</param>
internal sealed record EnlargementTask(EnlargementRequest Request, SourcePicture Source) : WorkTask
{
    /// <inheritdoc/>
    public override Urgency Urgency => Request.Urgency;

    /// <inheritdoc/>
    public override bool IsAskedLike(WorkTask other) =>
        other is EnlargementTask enlargement && Source == enlargement.Source && Request == enlargement.Request;

    /// <inheritdoc/>
    public override bool TakesMinutes() => true;
}
