using System.Text.Json;
using Snail.Imagery.Server.Line;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.Imagery.Server.Enlargements;

/// <summary>A picture to make larger.</summary>
/// <param name="Request">The request as it came.</param>
/// <param name="Source">The picture it came with.</param>
internal sealed record EnlargementTask(EnlargementRequest Request, SourcePicture Source) : WorkTask
{
    /// <inheritdoc/>
    public override Urgency Urgency => Request.Urgency;

    /// <summary>The enlargement as its client is told about it.</summary>
    public static EnlargementReport ReportOf(PlacedWork placed)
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

    /// <inheritdoc/>
    public override bool IsAskedLike(WorkTask other) =>
        other is EnlargementTask enlargement && Source == enlargement.Source && string.Equals(TextOf(Request), TextOf(enlargement.Request), StringComparison.Ordinal);

    /// <remarks>mflux cuts the last row and column off a picture whose sides are odd.</remarks>
    private static int EvenOf(int side) => side - side % 2;

    private static string TextOf(EnlargementRequest request) => JsonSerializer.Serialize(request, ServerJson.Default.EnlargementRequest);
}
