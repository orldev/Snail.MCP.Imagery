using Snail.Toolkit.Imagery.History;

namespace Snail.MCP.Imagery.Domain.History;

/// <summary>Finished work of this machine: how it was done, and over which files.</summary>
/// <param name="Entry">How it was done, as the client of the Imagery server tells it.</param>
/// <param name="Sources">The pictures it began with; empty for a drawing from words, and for work done before they were written down.</param>
/// <param name="Files">The pictures it was saved as; empty for work done before they were written down.</param>
public sealed record PastWork(HistoryEntry Entry, IReadOnlyList<WorkFile> Sources, IReadOnlyList<WorkFile> Files)
{
    /// <summary>The same work with only the picture of one number left of those it made.</summary>
    public PastWork Only(int number) => this with
    {
        Entry = Entry with
        {
            Pictures = [.. Entry.Pictures.Where(picture => picture.Number == number)],
            Silhouettes = [.. Entry.Silhouettes.Where(silhouette => silhouette.Number == number)]
        },
        Files = [.. Files.Where(file => file.Number == number)]
    };
}
