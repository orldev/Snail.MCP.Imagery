using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.MCP.Imagery.Application.History;

/// <summary>Finds how finished work was done, by its words, its day or a picture it made.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="history">What this machine remembers.</param>
public sealed class HistoryOperations(ILocalFiles files, IWorkHistory history)
{
    private const string NothingDone = "The history of this machine holds no work: it begins with the first picture drawn, cut out or enlarged through this server.";

    private const string NothingFits = "No work of the history fits these words, kind and days: fewer words or more days find more.";

    /// <summary>The work that fits, the newest first; for a file the work behind it, step by step.</summary>
    public async Task<Answer<HistoryList>> FindAsync(HistoryParameters parameters, CancellationToken cancellationToken)
    {
        if (ProblemOf(parameters) is { } problem)
            return problem;

        return parameters.File is { } file
            ? await OfPictureAsync(file, cancellationToken)
            : Answer.Ok(Found(parameters, cancellationToken));
    }

    private HistoryList Found(HistoryParameters parameters, CancellationToken cancellationToken)
    {
        IReadOnlyList<PastWork> works = history.Search(SearchOf(parameters), cancellationToken);

        if (works.Count > 0)
            return new HistoryList(works);

        bool isNarrowed = parameters is not { Words: null, Kind: null, Since: null, Until: null };
        bool isEmpty = !isNarrowed || history.Search(SearchOf(new HistoryParameters { Most = 1 }), cancellationToken).Count == 0;

        return new HistoryList([]) { Note = isEmpty ? NothingDone : NothingFits };
    }

    private async Task<Answer<HistoryList>> OfPictureAsync(string file, CancellationToken cancellationToken)
    {
        Answer<ReadOnlyMemory<byte>> read = await files.ReadAsync(file, cancellationToken);

        if (!read.TryGet(out ReadOnlyMemory<byte> picture))
            return read.As<HistoryList>();

        return MakerOf(picture.Span, cancellationToken) is { } maker
            ? Answer.Ok(new HistoryList(Behind(maker, cancellationToken)))
            : Refusals.NotFound(
                $"This machine has no history of the picture '{file}'.",
                "It was made by another program or on another machine, saved anew since, or its history was deleted. Search by words or days.");
    }

    /// <summary>The work that made a picture, with no other picture of it.</summary>
    /// <remarks>A drawing whose files were never written down is still found by the mark its picture carries.</remarks>
    private PastWork? MakerOf(ReadOnlySpan<byte> picture, CancellationToken cancellationToken)
    {
        if (MakerOf(WorkFile.HashOf(picture), DateTimeOffset.MaxValue, cancellationToken) is { } maker)
            return maker;

        return PictureMark.Find(picture) is { } mark ? history.Find(mark.Drawing)?.Only(mark.Number) : null;
    }

    private PastWork? MakerOf(string hash, DateTimeOffset before, CancellationToken cancellationToken) =>
        history.FindMaker(hash, before, cancellationToken) is { } maker ? maker.Only(maker.Files.First(file => file.Hash == hash).Number) : null;

    /// <summary>The work, then the work that made the pictures it began with, and so on to the first that this machine knows of.</summary>
    private List<PastWork> Behind(PastWork last, CancellationToken cancellationToken)
    {
        List<PastWork> works = [last];

        for (int next = 0; next < works.Count && works.Count < HistoryParameters.MaxFound; next++)
        {
            PastWork work = works[next];

            foreach (WorkFile source in work.Sources.TakeWhile(_ => works.Count < HistoryParameters.MaxFound))
            {
                if (MakerOf(source.Hash, work.Entry.EndedAt, cancellationToken) is { } maker && !works.Exists(known => IsSame(known, maker)))
                    works.Add(maker);
            }
        }

        return works;
    }

    /// <remarks>Two pictures of one drawing are two answers: each has a seed of its own.</remarks>
    private static bool IsSame(PastWork one, PastWork other) => one.Entry.Id == other.Entry.Id && one.Files.SequenceEqual(other.Files);

    private static HistorySearch SearchOf(HistoryParameters parameters)
    {
        IReadOnlyList<string> words = parameters.Words?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];
        DateTimeOffset since = parameters.Since is { } first ? BeginningOf(first) : DateTimeOffset.MinValue;
        DateTimeOffset until = parameters.Until is { } last && last < DateOnly.MaxValue ? BeginningOf(last.AddDays(1)) : DateTimeOffset.MaxValue;

        return new HistorySearch(words, parameters.Kind, since, until, parameters.Most);
    }

    /// <summary>Midnight of a day on this machine.</summary>
    /// <remarks>The first day there is has no midnight east of Greenwich that can be written down.</remarks>
    private static DateTimeOffset BeginningOf(DateOnly day) =>
        day == DateOnly.MinValue ? DateTimeOffset.MinValue : new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local));

    private AnswerFailure? ProblemOf(HistoryParameters parameters)
    {
        if (parameters.File is { } file)
        {
            return parameters is { Words: null, Kind: null, Since: null, Until: null }
                ? files.ProblemOfPicture("file", file)
                : Refusals.Arguments("file goes with no words, kind or days.", "A picture was made once: send file alone, or leave it out to search.");
        }

        return parameters.Most is < 1 or > HistoryParameters.MaxFound
            ? Refusals.Arguments($"most is {parameters.Most}; it is from 1 to {HistoryParameters.MaxFound}.", "Send how many of the newest works to answer with.")
            : null;
    }
}
