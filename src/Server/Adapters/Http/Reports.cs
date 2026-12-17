using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Imagery.Server.Domain.Enlargements;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>Work of the queue as its client is told about it.</summary>
internal static class Reports
{
    /// <summary>The drawing as its client is told about it.</summary>
    public static DrawingReport Drawing(QueuedWork queued)
    {
        Work work = queued.Work;
        DrawingTask task = (DrawingTask)work.Task;
        DrawingReport report = new()
        {
            Id = work.Id,
            State = (DrawingState)work.State,
            QueuedAhead = queued.Ahead,
            Model = work.Model,
            Revision = work.Result?.Revision,
            Engine = work.Result?.Engine,
            Steps = task.Steps,
            Urgency = task.Urgency,
            CreatedAt = work.AskedAt,
            StartedAt = work.StartedAt,
            EndedAt = work.EndedAt,
            ExpiresAt = work.KeptUntil,
            Failure = work.Result?.Failure,
            Pictures = work.Result?.Pictures ?? []
        };

        return report;
    }

    /// <summary>The cutout as its client is told about it.</summary>
    public static CutoutReport Cutout(QueuedWork queued)
    {
        Work work = queued.Work;
        CutoutTask task = (CutoutTask)work.Task;
        CutoutReport report = new()
        {
            Id = work.Id,
            State = (CutoutState)work.State,
            QueuedAhead = queued.Ahead,
            Model = work.Model,
            Revision = work.Result?.Revision,
            Engine = work.Result?.Engine,
            Urgency = task.Urgency,
            Width = task.Source.Width,
            Height = task.Source.Height,
            CreatedAt = work.AskedAt,
            StartedAt = work.StartedAt,
            EndedAt = work.EndedAt,
            ExpiresAt = work.KeptUntil,
            Failure = work.Result?.Failure,
            Silhouettes = work.Result?.Silhouettes ?? []
        };

        return report;
    }

    /// <summary>The enlargement as its client is told about it.</summary>
    public static EnlargementReport Enlargement(QueuedWork queued)
    {
        Work work = queued.Work;
        EnlargementTask task = (EnlargementTask)work.Task;
        EnlargementReport report = new()
        {
            Id = work.Id,
            State = (EnlargementState)work.State,
            QueuedAhead = queued.Ahead,
            Model = work.Model,
            Revision = work.Result?.Revision,
            Engine = work.Result?.Engine,
            Urgency = task.Urgency,
            Width = EvenOf(task.Source.Width * task.Request.Scale),
            Height = EvenOf(task.Source.Height * task.Request.Scale),
            CreatedAt = work.AskedAt,
            StartedAt = work.StartedAt,
            EndedAt = work.EndedAt,
            ExpiresAt = work.KeptUntil,
            Failure = work.Result?.Failure
        };

        return report;
    }

    /// <remarks>mflux cuts the last row and column off a picture whose sides are odd.</remarks>
    private static int EvenOf(int side) => side - side % 2;
}
