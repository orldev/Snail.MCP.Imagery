using Microsoft.Data.Sqlite;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Tests;

/// <summary>The store of the server, which fails the way it does on a full disk as many times as it is told.</summary>
/// <param name="store">The real one.</param>
/// <param name="sick">The member that fails.</param>
/// <param name="times">How many of its calls do.</param>
internal sealed class FailingStore(WorkStore store, string sick, int times = 1) : IWorkStore, IModelUsageStore
{
    private const int DiskFull = 13;

    private int _left = times;

    /// <summary>Whether it has failed as often as it was told.</summary>
    public bool IsWell => Volatile.Read(ref _left) <= 0;

    public void Add(Work work) => Well(nameof(Add)).Add(work);

    public Work? Find(Guid id) => Well(nameof(Find)).Find(id);

    public Work? TakeNext(DateTimeOffset now) => Well(nameof(TakeNext)).TakeNext(now);

    public void Finish(Guid id, WorkResult result, DateTimeOffset endedAt, DateTimeOffset keptUntil) => Well(nameof(Finish)).Finish(id, result, endedAt, keptUntil);

    public void PutBack(Guid id) => Well(nameof(PutBack)).PutBack(id);

    public IReadOnlyList<(Guid Id, int Interruptions)> CountInterrupted() => Well(nameof(CountInterrupted)).CountInterrupted();

    public void Remove(Guid id) => Well(nameof(Remove)).Remove(id);

    public IReadOnlyList<Guid> Expired(DateTimeOffset now) => Well(nameof(Expired)).Expired(now);

    public int CountAhead(Guid id) => Well(nameof(CountAhead)).CountAhead(id);

    public int CountUnfinished(string client) => Well(nameof(CountUnfinished)).CountUnfinished(client);

    public int CountUnfinishedWith(string model) => Well(nameof(CountUnfinishedWith)).CountUnfinishedWith(model);

    public int CountIn(WorkState state) => Well(nameof(CountIn)).CountIn(state);

    public void RecordUse(ModelUse use) => Well(nameof(RecordUse)).RecordUse(use);

    public IReadOnlyList<ModelUse> ModelUses() => Well(nameof(ModelUses)).ModelUses();

    public void AddInstallation(Installation installation) => Well(nameof(AddInstallation)).AddInstallation(installation);

    public IReadOnlyList<Installation> Installations() => Well(nameof(Installations)).Installations();

    public void FailInstallation(string model, ImageryRefusal failure) => Well(nameof(FailInstallation)).FailInstallation(model, failure);

    public void RemoveInstallation(string model) => Well(nameof(RemoveInstallation)).RemoveInstallation(model);

    private WorkStore Well(string member)
    {
        if (member == sick && Interlocked.Decrement(ref _left) >= 0)
            throw new SqliteException("database or disk is full", DiskFull);

        return store;
    }
}
