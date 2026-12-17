using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Queue;

/// <summary>Where work is asked for, looked up and removed, and where the worker takes the next one.</summary>
/// <remarks>
/// Taking work and removing it happen under one lock: what is removed while the worker takes it is either not taken or
/// stopped, never done for nobody.
/// </remarks>
internal sealed class WorkQueue(
    IWorkStore store,
    IModelUsageStore usage,
    IPictureFolders pictures,
    IModelStorage storage,
    ChangeSignal changes,
    TimeProvider time,
    IOptions<ServerSettings> settings)
{
    /// <summary>How many times work may be in the middle when the server dies before it is given up.</summary>
    /// <remarks>Work that takes the server down with it would otherwise do so after every restart.</remarks>
    public const int MaxInterruptions = 3;

    /// <summary>How many times work gives way to urgent work before it is done to its end.</summary>
    /// <remarks>It begins anew each time, so a client that asks urgently all day would keep it from ever being finished.</remarks>
    public const int MaxGivingWay = 2;

    private readonly Lock _gate = new();

    /// <summary>How many times the unfinished works gave way; forgotten with a restart, after which they begin anew anyway.</summary>
    private readonly Dictionary<Guid, int> _gaveWay = [];

    private RunningWork? _running;

    /// <summary>Accepts work, or finds what was already asked for under the same id.</summary>
    /// <param name="client">Who asks.</param>
    /// <param name="id">The id the client gave it.</param>
    /// <param name="task">What to do.</param>
    /// <param name="model">The model that does it.</param>
    /// <param name="sources">The files the work begins with, taken in when the work is accepted; none when it begins with nothing.</param>
    public EnqueueResult Ask(string client, Guid id, WorkTask task, KnownModel model, params IReadOnlyList<string> sources)
    {
        Work work = new()
        {
            Id = id,
            Client = client,
            Task = task,
            State = WorkState.Waiting,
            Model = model.Name,
            AskedAt = time.GetUtcNow()
        };
        EnqueueResult enqueued;

        lock (_gate)
        {
            if (store.Find(id) is { } known)
                return Repeated(client, known, task);

            if (RefusalToBegin(client, model) is { } refused)
                return new EnqueueResult(null, Refusal: refused);

            pictures.KeepSources(id, sources);
            store.Add(work);
            MakeWayFor(task);
            enqueued = new EnqueueResult(Placed(work), IsNew: true);
        }

        changes.Announce();

        return enqueued;
    }

    /// <summary>A client's work of one kind; null when it has none of that id.</summary>
    public QueuedWork? Find<TTask>(string client, Guid id)
        where TTask : WorkTask =>
        store.Find(id) is { Task: TTask } work && IsOf(client, work) ? Placed(work) : null;

    /// <summary>A client's work once its state changes, or as it is when <paramref name="wait"/> is over or it is finished.</summary>
    public async Task<QueuedWork?> FindChangedAsync<TTask>(string client, Guid id, TimeSpan wait, CancellationToken cancellationToken)
        where TTask : WorkTask
    {
        QueuedWork? first = Find<TTask>(client, id);

        return await changes.WaitForAsync(() => Find<TTask>(client, id), HasMoved, wait, cancellationToken);

        bool HasMoved(QueuedWork queued) =>
            queued.Work.State is not (WorkState.Waiting or WorkState.Running) || queued.Work.State != first?.Work.State;
    }

    /// <summary>Removes a client's work: out of the queue, off the engine or off the disk; false when it has none of that id.</summary>
    public bool TryRemove<TTask>(string client, Guid id)
        where TTask : WorkTask
    {
        lock (_gate)
        {
            if (store.Find(id) is not { Task: TTask } work || !IsOf(client, work))
                return false;

            store.Remove(id);
            _gaveWay.Remove(id);
            pictures.RemoveSources(id);

            if (_running is { } running && running.Work.Id == id)
                running.Remove();
            else
                pictures.Remove(id);
        }

        changes.Announce();

        return true;
    }

    /// <summary>Withdraws a model when no unfinished work needs it; answers with how much does.</summary>
    /// <remarks>Under the lock of the queue, so no work is accepted between the count and the withdrawal.</remarks>
    public int Withdraw(KnownModel model)
    {
        lock (_gate)
        {
            int unfinished = store.CountUnfinishedWith(model.Name);

            if (unfinished == 0)
                storage.Withdraw(model);

            return unfinished;
        }
    }

    /// <summary>Takes the first work of the queue; null when nobody waits.</summary>
    public RunningWork? TakeNext()
    {
        lock (_gate)
            _running = store.TakeNext(time.GetUtcNow()) is { } work ? new RunningWork(work) : null;

        if (_running is not null)
            changes.Announce();

        return _running;
    }

    /// <summary>Writes down how the running work ended, or drops its files when its client removed it meanwhile.</summary>
    /// <remarks>
    /// Removed work is written nowhere, and its sources are not touched: its id may already name new work that waits. The end is
    /// written before anything is deleted: a file the disk does not let go of would have the work done again.
    /// </remarks>
    public void Finish(RunningWork running, WorkResult result)
    {
        Work work = running.Work;
        DateTimeOffset now = time.GetUtcNow();

        lock (_gate)
        {
            _running = null;
            _gaveWay.Remove(work.Id);

            if (result.Failure is null)
                usage.RecordUse(new ModelUse(work.Model, work.Client, now));

            if (!running.IsRemoved)
            {
                store.Finish(work.Id, result, now, now + settings.Value.KeptFor);
                pictures.RemoveSources(work.Id);
            }

            if (running.IsRemoved || result.Failure is not null)
                pictures.Remove(work.Id);
        }

        changes.Announce();
    }

    /// <summary>Gives the running work back to the queue: the server stops or urgent work came, and the work is not to blame.</summary>
    public void PutBack(RunningWork running)
    {
        lock (_gate)
        {
            _running = null;

            if (!running.IsRemoved)
                store.PutBack(running.Work.Id);

            pictures.Remove(running.Work.Id);
        }

        changes.Announce();
    }

    /// <summary>Settles what was left in the middle: back into the queue, or given up after <see cref="MaxInterruptions"/>.</summary>
    /// <remarks>Called only while nothing runs: at the start, and after a failure of the queue itself.</remarks>
    public void Recover()
    {
        DateTimeOffset now = time.GetUtcNow();
        ImageryRefusal reason = new(
            $"The server was interrupted {MaxInterruptions} times in the middle of this.",
            "The work may be what stops it: ask for a smaller picture, or look into the server's log.",
            RefusalTypes.Interrupted);

        lock (_gate)
        {
            _running = null;

            foreach ((Guid id, int interruptions) in store.CountInterrupted())
            {
                if (interruptions < MaxInterruptions)
                    store.PutBack(id);
                else
                    store.Finish(id, WorkResult.Failed(reason), now, now + settings.Value.KeptFor);
            }
        }

        changes.Announce();
    }

    /// <summary>Forgets the work whose keeping time is over, with its files, and the files of no work.</summary>
    public int RemoveExpired()
    {
        lock (_gate)
        {
            IReadOnlyList<Guid> expired = store.Expired(time.GetUtcNow());

            foreach (Guid id in expired)
            {
                store.Remove(id);
                pictures.RemoveSources(id);
                pictures.Remove(id);
            }

            pictures.RemoveStrays(id => id == _running?.Work.Id || store.Find(id) is not null);

            return expired.Count;
        }
    }

    /// <summary>Has the running work give way when it would keep an urgent <paramref name="task"/> waiting for minutes.</summary>
    private void MakeWayFor(WorkTask task)
    {
        if (task.Urgency != Urgency.High || _running is not { IsRemoved: false, IsGivingWay: false } running)
            return;

        Work slower = running.Work;
        int times = _gaveWay.GetValueOrDefault(slower.Id);

        if (slower.Task.Urgency == Urgency.High || !slower.Task.TakesMinutes() || times == MaxGivingWay)
            return;

        _gaveWay[slower.Id] = times + 1;
        running.GiveWay();
    }

    private EnqueueResult Repeated(string client, Work known, WorkTask task)
    {
        if (IsOf(client, known) && known.Task.IsAskedLike(task))
            return new EnqueueResult(Placed(known));

        ImageryRefusal reason = new("This id already names different work.", "Give every piece of work an id of its own.", RefusalTypes.Conflict);

        return new EnqueueResult(null, Refusal: reason);
    }

    private ImageryRefusal? RefusalToBegin(string client, KnownModel model)
    {
        if (!storage.IsInstalled(model))
            return Refusals.NotInstalled(model.Name);

        int unfinished = store.CountUnfinished(client);

        return unfinished < settings.Value.MaxUnfinished
            ? null
            : new ImageryRefusal($"{unfinished} pieces of work of this client are not finished, and that is the most it may have.", "Wait for some to finish, or remove those nobody needs.", RefusalTypes.TooMany);
    }

    private QueuedWork Placed(Work work) => new(work, store.CountAhead(work.Id));

    private static bool IsOf(string client, Work work) => string.Equals(work.Client, client, StringComparison.Ordinal);
}
