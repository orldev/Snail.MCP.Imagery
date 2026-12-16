using Snail.Imagery.Server.Domain.Line;
using Snail.Imagery.Server.Domain.Pictures;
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

    /// <summary>The cutout as its client is told about it.</summary>
    public static CutoutReport ReportOf(PlacedWork placed)
    {
        Work work = placed.Work;
        CutoutTask task = (CutoutTask)work.Task;
        CutoutReport report = new()
        {
            Id = work.Id,
            State = (CutoutState)work.State,
            Ahead = placed.Ahead,
            Model = work.Model,
            Revision = work.Outcome?.Revision,
            Engine = work.Outcome?.Engine,
            Urgency = task.Urgency,
            Width = task.Source.Width,
            Height = task.Source.Height,
            AskedAt = work.AskedAt,
            StartedAt = work.StartedAt,
            EndedAt = work.EndedAt,
            KeptUntil = work.KeptUntil,
            Failure = work.Outcome?.Failure,
            Silhouettes = work.Outcome?.Silhouettes ?? []
        };

        return report;
    }

    /// <inheritdoc/>
    public override bool IsAskedLike(WorkTask other) =>
        other is CutoutTask cutout
        && Source == cutout.Source
        && Request.Boxes.SequenceEqual(cutout.Request.Boxes)
        && Request with { Boxes = cutout.Request.Boxes } == cutout.Request;
}
