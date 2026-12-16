using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Queue;

namespace Snail.Imagery.Server.Application.Queue;

/// <summary>Does the work whose tasks are <typeparamref name="TTask"/>.</summary>
internal abstract class WorkHandler<TTask> : IWorkHandler
    where TTask : WorkTask
{
    /// <inheritdoc/>
    public bool CanDo(WorkTask task) => task is TTask;

    /// <inheritdoc/>
    public TimeSpan LimitOf(WorkTask task) => LimitOf((TTask)task);

    /// <inheritdoc/>
    public Task<WorkResult> DoAsync(Guid id, WorkTask task, KnownModel model, CancellationToken cancellationToken) =>
        DoAsync(id, (TTask)task, model, cancellationToken);

    /// <summary>How long a task of this kind may take.</summary>
    protected abstract TimeSpan LimitOf(TTask task);

    /// <summary>Does a task of this kind.</summary>
    protected abstract Task<WorkResult> DoAsync(Guid id, TTask task, KnownModel model, CancellationToken cancellationToken);
}
