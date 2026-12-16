using System.Text.Json;
using Snail.Imagery.Server.Line;
using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Drawings;

/// <summary>A drawing to make.</summary>
/// <param name="Request">The request as it came.</param>
/// <param name="Steps">Steps of the model.</param>
/// <param name="Seeds">The seeds, the one the server picked among them.</param>
internal sealed record DrawingTask(DrawingRequest Request, int Steps, IReadOnlyList<int> Seeds) : WorkTask
{
    /// <summary>The photos it begins with, in their order; none when it is drawn from words alone.</summary>
    /// <remarks>Set and not a parameter: the line of an earlier server holds drawings that do not have it.</remarks>
    public IReadOnlyList<SourcePicture> Photos { get; set; } = [];

    /// <inheritdoc/>
    public override Urgency Urgency => Request.Urgency;

    /// <summary>The drawing <paramref name="request"/> asks for, what it leaves open chosen.</summary>
    public static DrawingTask Of(DrawingRequest request, IReadOnlyList<SourcePicture> photos, DrawingHabits habits)
    {
        int steps = request.Steps ?? habits.UsualSteps;
        IReadOnlyList<int> seeds = request.Seeds.Count > 0 ? request.Seeds : [Random.Shared.Next()];

        return new DrawingTask(request, steps, seeds) { Photos = photos };
    }

    /// <summary>The drawing as its client is told about it.</summary>
    public static DrawingReport ReportOf(PlacedWork placed)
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

    /// <inheritdoc/>
    public override bool IsAskedLike(WorkTask other) =>
        other is DrawingTask drawing && Photos.SequenceEqual(drawing.Photos) && string.Equals(TextOf(Request), TextOf(drawing.Request), StringComparison.Ordinal);

    private static string TextOf(DrawingRequest request) => JsonSerializer.Serialize(request, ServerJson.Default.DrawingRequest);
}
