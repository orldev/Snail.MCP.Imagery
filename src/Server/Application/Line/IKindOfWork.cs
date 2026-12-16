using Snail.Imagery.Server.Domain.Line;
using Snail.Imagery.Server.Domain.Models;

namespace Snail.Imagery.Server.Application.Line;

/// <summary>One kind of work: what the worker asks when the line gives it a task.</summary>
internal interface IKindOfWork
{
    /// <summary>Whether <paramref name="task"/> is of this kind.</summary>
    bool CanDo(WorkTask task);

    /// <summary>How long <paramref name="task"/> may take before it is stopped.</summary>
    TimeSpan LimitOf(WorkTask task);

    /// <summary>Does <paramref name="task"/> and takes in what came of it.</summary>
    Task<WorkOutcome> DoAsync(Guid id, WorkTask task, KnownModel model, CancellationToken cancellationToken);
}
