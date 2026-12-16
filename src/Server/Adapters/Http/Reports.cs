using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Imagery.Server.Domain.Enlargements;
using Snail.Imagery.Server.Domain.Line;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>Work of the line as its client is told about it.</summary>
internal static class Reports
{
    /// <summary>The drawing as its client is told about it.</summary>
    public static DrawingReport Drawing(PlacedWork placed)
    {
        Work work = placed.Work;
        DrawingTask task = (DrawingTask)work.Task;
        DrawingReport report = new()
        {
            Id = work.Id,
            State = (DrawingState)work.State,
            Ahead = placed.Ahead,
            Model = work.Model,
            Revision = work.Outcome?.Revision,
            Engine = work.Outcome?.Engine,
            Steps = task.Steps,
            Urgency = task.Urgency,
            AskedAt = work.AskedAt,
            StartedAt = work.StartedAt,
            EndedAt = work.EndedAt,
            KeptUntil = work.KeptUntil,
            Failure = work.Outcome?.Failure,
            Pictures = work.Outcome?.Pictures ?? []
        };

        return report;
    }

    /// <summary>The cutout as its client is told about it.</summary>
    public static CutoutReport Cutout(PlacedWork placed)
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

    /// <summary>The enlargement as its client is told about it.</summary>
    public static EnlargementReport Enlargement(PlacedWork placed)
    {
        Work work = placed.Work;
        EnlargementTask task = (EnlargementTask)work.Task;
        EnlargementReport report = new()
        {
            Id = work.Id,
            State = (EnlargementState)work.State,
            Ahead = placed.Ahead,
            Model = work.Model,
            Revision = work.Outcome?.Revision,
            Engine = work.Outcome?.Engine,
            Urgency = task.Urgency,
            Width = EvenOf(task.Source.Width * task.Request.Scale),
            Height = EvenOf(task.Source.Height * task.Request.Scale),
            AskedAt = work.AskedAt,
            StartedAt = work.StartedAt,
            EndedAt = work.EndedAt,
            KeptUntil = work.KeptUntil,
            Failure = work.Outcome?.Failure
        };

        return report;
    }

    /// <remarks>mflux cuts the last row and column off a picture whose sides are odd.</remarks>
    private static int EvenOf(int side) => side - side % 2;
}
