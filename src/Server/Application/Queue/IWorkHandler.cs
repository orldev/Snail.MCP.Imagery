using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Queue;

namespace Snail.Imagery.Server.Application.Queue;

/// <summary>Does one kind of work: what the worker asks when the queue gives it a task.</summary>
internal interface IWorkHandler
{
    /// <summary>Whether <paramref name="task"/> is of this kind.</summary>
    bool CanDo(WorkTask task);

    /// <summary>How long <paramref name="task"/> may take before it is stopped.</summary>
    TimeSpan LimitOf(WorkTask task);

    /// <summary>Does <paramref name="task"/> and takes in what came of it.</summary>
    Task<WorkResult> DoAsync(Guid id, WorkTask task, KnownModel model, CancellationToken cancellationToken);
}
