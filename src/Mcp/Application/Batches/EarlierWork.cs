using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.Batches;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Hosting.Answers;

namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>What earlier calls have done of a batch, so that a stopped one goes on from where it was.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="works">The works of the history asked for with the same parameters.</param>
/// <param name="results">How many files of each work the call asks for: a mask it does not ask for may be gone.</param>
internal sealed class EarlierWork(ILocalFiles files, IEnumerable<PastWork> works, int results)
{
    private readonly ILookup<string, PastWork> _bySource = works
        .Where(work => work.Sources.Count == 1 && work.Files.Count > 0)
        .ToLookup(work => work.Sources[0].Path, StringComparer.Ordinal);

    /// <summary>What was made from the picture in the same folder; null when nothing was, when it is gone, or when the picture has changed since.</summary>
    public async Task<BatchedPicture?> FindAsync(PlacedPicture placed, CancellationToken cancellationToken)
    {
        IReadOnlyList<PastWork> candidates = [.. _bySource[placed.Picture].Where(work => IsStillThere(work, placed))];

        if (candidates.Count == 0)
            return null;

        Answer<ReadOnlyMemory<byte>> read = await files.ReadAsync(placed.Picture, cancellationToken);

        if (!read.TryGet(out ReadOnlyMemory<byte> picture))
            return null;

        string hash = WorkFile.HashOf(picture.Span);

        return candidates.FirstOrDefault(work => work.Sources[0].Hash == hash) is { } done
            ? new BatchedPicture(placed.Picture, done.Files[0].Path, results > 1 ? done.Files[1].Path : null, IsSkipped: true)
            : null;
    }

    private bool IsStillThere(PastWork work, PlacedPicture placed) =>
        work.Files.Count >= results && work.Files.Take(results).All(file => Path.GetDirectoryName(file.Path) == Path.GetDirectoryName(placed.File) && files.VersionOf(file.Path) is not null);
}
