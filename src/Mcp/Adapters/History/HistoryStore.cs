using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.History;
using Snail.Toolkit.Imagery.History;

namespace Snail.MCP.Imagery.Adapters.History;

/// <summary>How the work of this machine was done, a small file for each.</summary>
/// <remarks>
/// A file for each and not one for all: several servers write at once, one for every window of the agent, and none waits for another.
/// A name begins with the moment the work was asked for, as its id does, so the names alone give the order.
/// </remarks>
/// <param name="folder">Where the files lie.</param>
/// <param name="logger">Told when one cannot be read or written.</param>
/// <param name="most">How many works are kept; the oldest leave when a new one comes.</param>
public sealed partial class HistoryStore(string folder, ILogger<HistoryStore> logger, int most = HistoryStore.MaxKept) : IHistoryStore, IWorkHistory
{
    /// <summary>The most works that are kept unless another number is given.</summary>
    /// <remarks>Ten thousand take 39 MB of the disk, and a search through all of them 0.2 seconds. A bound in days would take the history of somebody who draws seldom.</remarks>
    public const int MaxKept = 10_000;

    private const string Extension = ".json";

    /// <inheritdoc/>
    public Task AddAsync(HistoryEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);

        Write(new PastWork(entry, [], []));
        Trim();

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void AddSources(Guid id, IReadOnlyList<WorkFile> sources) => Change(id, work => work with { Sources = sources });

    /// <inheritdoc/>
    public void AddFile(Guid id, WorkFile file) => Change(id, work => work with { Files = [.. work.Files, file] });

    /// <inheritdoc/>
    public PastWork? Find(Guid id)
    {
        string file = FileOf(id);

        return File.Exists(file) ? Read(file) : null;
    }

    /// <inheritdoc/>
    public PastWork? FindMaker(string hash, DateTimeOffset before, CancellationToken cancellationToken) =>
        All(cancellationToken).FirstOrDefault(work => work.Entry.EndedAt < before && work.Files.Any(file => file.Hash == hash));

    /// <inheritdoc/>
    public IReadOnlyList<PastWork> Search(HistorySearch search, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);

        return [.. All(cancellationToken).Where(search.IsFor).Take(search.Most)];
    }

    /// <summary>Everything that can be read, the newest first, each file opened only when it is reached.</summary>
    private IEnumerable<PastWork> All(CancellationToken cancellationToken)
    {
        foreach (string file in NewestFirst())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (Read(file) is { } work)
                yield return work;
        }
    }

    private IEnumerable<string> NewestFirst() =>
        Directory.Exists(folder) ? Directory.GetFiles(folder, $"*{Extension}").OrderDescending(StringComparer.Ordinal) : [];

    /// <remarks>The new work is written by now, and the next one tries again: what cannot be deleted is no failure of either.</remarks>
    private void Trim()
    {
        try
        {
            foreach (string file in NewestFirst().Skip(most))
                File.Delete(file);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            LogUntrimmed(logger, failure);
        }
    }

    /// <remarks>The pictures are made and saved by now: a disk that takes no more must not take them from their caller.</remarks>
    private void Change(Guid id, Func<PastWork, PastWork> change)
    {
        if (Find(id) is not { } work)
            return;

        try
        {
            Write(change(work));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            LogUnwritten(logger, id, failure);
        }
    }

    private void Write(PastWork work) => PrivateFile.Write(FileOf(work.Entry.Id), JsonSerializer.SerializeToUtf8Bytes(work, HistoryJson.Default.PastWork));

    private string FileOf(Guid id) => Path.Combine(folder, $"{id:N}{Extension}");

    private PastWork? Read(string file)
    {
        try
        {
            return JsonNode.Parse(File.ReadAllBytes(file)) is JsonObject read ? WorkOf(read) : null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or JsonException)
        {
            LogUnreadable(logger, file, failure);

            return null;
        }
    }

    /// <remarks>The first files held the entry alone, only drawings had one, and nothing in it said which of them began with photos.</remarks>
    private static PastWork? WorkOf(JsonObject read)
    {
        if (read.ContainsKey("entry"))
            return read.Deserialize(HistoryJson.Default.PastWork);

        return read.Deserialize(HistoryJson.Default.HistoryEntry) is { } entry
            ? new PastWork(entry with { Kind = entry.Photos > 0 ? WorkKind.Editing : WorkKind.Drawing }, [], [])
            : null;
    }

    [LoggerMessage(LogLevel.Warning, "The history at {File} cannot be read and is passed over.")]
    private static partial void LogUnreadable(ILogger logger, string file, Exception failure);

    [LoggerMessage(LogLevel.Warning, "The oldest works of the history cannot be deleted.")]
    private static partial void LogUntrimmed(ILogger logger, Exception failure);

    [LoggerMessage(LogLevel.Warning, "The files of the work {Id} cannot be added to its history.")]
    private static partial void LogUnwritten(ILogger logger, Guid id, Exception failure);
}
