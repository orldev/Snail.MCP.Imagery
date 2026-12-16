using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Line;

/// <summary>What asking for work came to: the work, new or already there, or a refusal.</summary>
/// <param name="Placed">The work; null when it was refused.</param>
/// <param name="IsNew">Whether this call made it.</param>
/// <param name="Refused">Why not; null when it was accepted.</param>
internal sealed record Asked(PlacedWork? Placed, bool IsNew = false, Refused? Refused = null);

/// <summary>Where drawings and cutouts are asked for, looked up and removed, and where the worker takes the next one.</summary>
/// <remarks>
/// Taking work and removing it happen under one lock: what is removed while the worker takes it is either not taken or
/// stopped, never done for nobody.
/// </remarks>
internal sealed class LineDesk(LineStore store, PictureFolders pictures, ModelShelf shelf, Changes changes, TimeProvider time, IOptions<ServerSettings> settings)
{
    /// <summary>How many times work may be in the middle when the server dies before it is given up.</summary>
    /// <remarks>Work that takes the server down with it would otherwise do so after every restart.</remarks>
    public const int MostInterruptions = 3;

    private readonly Lock _gate = new();

    private RunningWork? _running;

    /// <summary>Accepts work, or finds what was already asked for under the same id.</summary>
    /// <param name="client">Who asks.</param>
    /// <param name="id">The id the client gave it.</param>
    /// <param name="task">What to do.</param>
    /// <param name="model">The model that does it.</param>
    /// <param name="sources">The files the work begins with, taken in when the work is accepted; none when it begins with nothing.</param>
    public Asked Ask(string client, Guid id, WorkTask task, KnownModel model, params IReadOnlyList<string> sources)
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
        Asked asked;

        lock (_gate)
        {
            if (store.Find(id) is { } known)
                return Repeated(client, known, task);

            if (RefusalToBegin(client, model) is { } refused)
                return new Asked(null, Refused: refused);

            pictures.KeepSources(id, sources);
            store.Add(work);
            asked = new Asked(Placed(work), IsNew: true);
        }

        changes.Announce();

        return asked;
    }

    /// <summary>A client's work of one kind; null when it has none of that id.</summary>
    public PlacedWork? Find<TTask>(string client, Guid id)
        where TTask : WorkTask =>
        store.Find(id) is { Task: TTask } work && IsOf(client, work) ? Placed(work) : null;

    /// <summary>A client's work once its state changes, or as it is when <paramref name="wait"/> is over or it is finished.</summary>
    public async Task<PlacedWork?> FindChangedAsync<TTask>(string client, Guid id, TimeSpan wait, CancellationToken cancellationToken)
        where TTask : WorkTask
    {
        PlacedWork? first = Find<TTask>(client, id);

        return await changes.WaitForAsync(() => Find<TTask>(client, id), HasMoved, wait, cancellationToken);

        bool HasMoved(PlacedWork placed) =>
            placed.Work.State is not (WorkState.Waiting or WorkState.Running) || placed.Work.State != first?.Work.State;
    }

    /// <summary>Removes a client's work: out of the line, off the engine or off the disk; false when it has none of that id.</summary>
    public bool TryRemove<TTask>(string client, Guid id)
        where TTask : WorkTask
    {
        lock (_gate)
        {
            if (store.Find(id) is not { Task: TTask } work || !IsOf(client, work))
                return false;

            store.Remove(id);
            pictures.RemoveSources(id);

            if (_running is { } running && running.Work.Id == id)
                running.Remove();
            else
                pictures.Remove(id);
        }

        changes.Announce();

        return true;
    }

    /// <summary>Takes a model off the shelf when no unfinished work needs it; answers with how much does.</summary>
    /// <remarks>Under the lock of the line, so no work is accepted between the count and the withdrawal.</remarks>
    public int Withdraw(KnownModel model)
    {
        lock (_gate)
        {
            int unfinished = store.CountUnfinishedWith(model.Name);

            if (unfinished == 0)
                shelf.Withdraw(model);

            return unfinished;
        }
    }

    /// <summary>Takes the first work of the line; null when nobody waits.</summary>
    public RunningWork? TakeNext()
    {
        lock (_gate)
            _running = store.TakeNext(time.GetUtcNow()) is { } work ? new RunningWork(work) : null;

        if (_running is not null)
            changes.Announce();

        return _running;
    }

    /// <summary>Writes down how the running work ended, or drops its files when its client removed it meanwhile.</summary>
    /// <remarks>Removed work is written nowhere, and its sources are not touched: its id may already name new work that waits.</remarks>
    public void Finish(RunningWork running, WorkOutcome outcome)
    {
        Work work = running.Work;
        DateTimeOffset now = time.GetUtcNow();

        lock (_gate)
        {
            _running = null;

            if (outcome.Failure is null)
                store.RecordUse(new ModelUse(work.Model, work.Client, now));

            if (running.IsRemoved || outcome.Failure is not null)
                pictures.Remove(work.Id);

            if (!running.IsRemoved)
            {
                pictures.RemoveSources(work.Id);
                store.Finish(work.Id, outcome, now, now + settings.Value.KeptFor);
            }
        }

        changes.Announce();
    }

    /// <summary>Gives the running work back to the line: the server stops, and the work is not to blame.</summary>
    public void PutBack(RunningWork running)
    {
        lock (_gate)
        {
            _running = null;

            if (!running.IsRemoved)
                store.PutBack(running.Work.Id);

            pictures.Remove(running.Work.Id);
        }
    }

    /// <summary>Settles what a server that died left in the middle: back into the line, or given up after <see cref="MostInterruptions"/>.</summary>
    public void Recover()
    {
        DateTimeOffset now = time.GetUtcNow();
        ImageryRefusal reason = new(
            $"The server stopped {MostInterruptions} times in the middle of this.",
            "The work may be what stops it: ask for a smaller picture, or look into the server's log.",
            RefusalTypes.Interrupted);

        foreach ((Guid id, int interruptions) in store.CountInterrupted())
        {
            if (interruptions < MostInterruptions)
                store.PutBack(id);
            else
                store.Finish(id, WorkOutcome.Failed(reason), now, now + settings.Value.KeptFor);
        }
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

    private Asked Repeated(string client, Work known, WorkTask task)
    {
        if (IsOf(client, known) && known.Task.IsAskedLike(task))
            return new Asked(Placed(known));

        ImageryRefusal reason = new("This id already names different work.", "Give every drawing and every cutout an id of its own.", RefusalTypes.Conflict);

        return new Asked(null, Refused: new Refused(StatusCodes.Status409Conflict, reason));
    }

    private Refused? RefusalToBegin(string client, KnownModel model)
    {
        if (!shelf.IsInstalled(model))
        {
            ImageryRefusal absent = new($"The model '{model.Name}' is not installed on the server.", "Install it first, or name another: /models says which are there.", RefusalTypes.NotInstalled);

            return new Refused(StatusCodes.Status409Conflict, absent);
        }

        int unfinished = store.CountUnfinished(client);

        if (unfinished < settings.Value.MostUnfinished)
            return null;

        ImageryRefusal tooMany = new($"{unfinished} drawings and cutouts of this client are not finished, and that is the most it may have.", "Wait for some to finish, or remove those nobody needs.", RefusalTypes.TooMany);

        return new Refused(StatusCodes.Status429TooManyRequests, tooMany);
    }

    private PlacedWork Placed(Work work) => new(work, store.CountAhead(work.Id));

    private static bool IsOf(string client, Work work) => string.Equals(work.Client, client, StringComparison.Ordinal);
}
