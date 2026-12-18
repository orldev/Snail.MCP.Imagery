using System.Text.Json.Serialization.Metadata;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>What every kind of work is answered alike: accepted, followed, removed, and its files read.</summary>
/// <typeparam name="TTask">The kind of work.</typeparam>
/// <typeparam name="TReport">What its client is told.</typeparam>
/// <param name="reportOf">The work as its client is told about it.</param>
/// <param name="type">How that is written.</param>
/// <param name="missing">The refusal for an id that names no such work.</param>
/// <param name="fileless">The refusal for a file the work does not have.</param>
internal sealed class WorkAnswers<TTask, TReport>(Func<QueuedWork, TReport> reportOf, JsonTypeInfo<TReport> type, ImageryError missing, ImageryError fileless)
    where TTask : WorkTask
{
    /// <summary>The answer to a request for work: 202 for new work, 200 for work asked for before.</summary>
    public IResult Of(EnqueueResult enqueued)
    {
        if (enqueued.Queued is null)
            return enqueued.Refusal!.ToResult();

        int status = enqueued.IsNew ? StatusCodes.Status202Accepted : StatusCodes.Status200OK;

        return TypedResults.Json(reportOf(enqueued.Queued), type, statusCode: status);
    }

    /// <summary>Where the work stands, once that changes or <paramref name="wait"/> is over.</summary>
    public async Task<IResult> FindAsync(Guid id, string? wait, Caller caller, WorkQueue queue, CancellationToken cancellationToken)
    {
        if (Waits.Of(wait) is not { } limit)
            return Waits.ProblemOf(wait).ToResult();

        QueuedWork? queued = await queue.FindChangedAsync<TTask>(caller.Name, id, limit, cancellationToken);

        return queued is null ? missing.ToResult() : TypedResults.Json(reportOf(queued), type);
    }

    /// <summary>Removes the work.</summary>
    public IResult Remove(Guid id, Caller caller, WorkQueue queue) =>
        queue.TryRemove<TTask>(caller.Name, id) ? TypedResults.NoContent() : missing.ToResult();

    /// <summary>A file of the work.</summary>
    /// <remarks>The outcome decides and not the disk: a file half taken in is not a picture yet.</remarks>
    /// <param name="id">The id the client gave the work.</param>
    /// <param name="number">The number of the file in it.</param>
    /// <param name="kind">Which file of that number.</param>
    /// <param name="caller">Who asks.</param>
    /// <param name="queue">Where the work is looked up.</param>
    /// <param name="pictures">Where its files lie.</param>
    public IResult Read(Guid id, int number, PictureKind kind, Caller caller, WorkQueue queue, IPictureFolders pictures)
    {
        if (queue.Find<TTask>(caller.Name, id) is not { } queued)
            return missing.ToResult();

        string? file = queued.Work.Result?.Holds(number) is true ? pictures.Find(id, number, kind) : null;

        return file is null ? fileless.ToResult() : TypedResults.PhysicalFile(file, kind.MediaType);
    }
}
