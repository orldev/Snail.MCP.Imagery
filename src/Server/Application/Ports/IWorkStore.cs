using Snail.Imagery.Server.Domain.Queue;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>The queue of work, kept so that it survives a restart.</summary>
internal interface IWorkStore
{
    /// <summary>Puts work at the end of the queue; nothing happens when its id is taken.</summary>
    void Add(Work work);

    /// <summary>The work of that id, whoever's it is; null when there is none.</summary>
    Work? Find(Guid id);

    /// <summary>Takes the first work of the queue and marks it as begun; null when nobody waits.</summary>
    Work? TakeNext(DateTimeOffset now);

    /// <summary>Writes down how work ended; nothing happens when it was removed meanwhile.</summary>
    void Finish(Guid id, WorkResult result, DateTimeOffset endedAt, DateTimeOffset keptUntil);

    /// <summary>Puts work stopped in the middle back where it stood in the queue.</summary>
    void PutBack(Guid id);

    /// <summary>Counts an interruption for all work a dead server left in the middle, and answers with it and the counts.</summary>
    IReadOnlyList<(Guid Id, int Interruptions)> CountInterrupted();

    /// <summary>Forgets work.</summary>
    void Remove(Guid id);

    /// <summary>The work whose keeping time is over.</summary>
    IReadOnlyList<Guid> Expired(DateTimeOffset now);

    /// <summary>How many pieces of work come before this one: the one being done and those that wait ahead of it.</summary>
    int CountAhead(Guid id);

    /// <summary>How many pieces of work of a client are not finished.</summary>
    int CountUnfinished(string client);

    /// <summary>How many pieces of work of all clients are not finished and need a model.</summary>
    int CountUnfinishedWith(string model);

    /// <summary>How many pieces of work of all clients stand in <paramref name="state"/>.</summary>
    int CountIn(WorkState state);
}
