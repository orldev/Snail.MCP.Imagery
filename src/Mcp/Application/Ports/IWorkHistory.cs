using Snail.MCP.Imagery.Domain.History;

namespace Snail.MCP.Imagery.Application.Ports;

/// <summary>The finished work of this machine: the client of the Imagery server writes how it was done, and the files are added here.</summary>
/// <remarks>The client never learns of the files: it is handed bytes and answers with bytes.</remarks>
public interface IWorkHistory
{
    /// <summary>Adds the pictures the work began with; work the history does not have stays unknown.</summary>
    void AddSources(Guid id, IReadOnlyList<WorkFile> sources);

    /// <summary>Adds a picture the work was saved as; work the history does not have stays unknown.</summary>
    void AddFile(Guid id, WorkFile file);

    /// <summary>The work of an id; null when there is none.</summary>
    PastWork? Find(Guid id);

    /// <summary>The newest work finished before a moment that made a picture with this hash; null when there is none.</summary>
    PastWork? FindMaker(string hash, DateTimeOffset before, CancellationToken cancellationToken);

    /// <summary>The work that fits, the newest first.</summary>
    IReadOnlyList<PastWork> Search(HistorySearch search, CancellationToken cancellationToken);
}
