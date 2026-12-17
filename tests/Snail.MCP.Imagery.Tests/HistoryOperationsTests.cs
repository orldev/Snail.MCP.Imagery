using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Application.History;
using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.History;

namespace Snail.MCP.Imagery.Tests;

/// <summary>What the history says of the work behind a picture, and of nothing found.</summary>
public sealed class HistoryOperationsTests : IDisposable
{
    private readonly string _root = TestFolder.Create();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>Every work began with two pictures made by other works, without an end: the answer still holds no more than it may.</summary>
    [Fact]
    public async Task FindAsync_OfAPictureWithoutAnEndBehindIt_AnswersNoMoreThanTheMost()
    {
        string file = Path.Combine(_root, "lemon.png");
        await File.WriteAllBytesAsync(file, [1, 2, 3]);

        HistoryList found = (await new HistoryOperations(new LocalFiles(), new History([])).FindAsync(new HistoryParameters { File = file }, CancellationToken.None)).Value!;

        Assert.Equal(HistoryParameters.MaxFound, found.Works.Count);
    }

    /// <summary>A search that fits nothing says so, apart from a history that holds nothing yet.</summary>
    [Theory]
    [InlineData(true, "No work of the history fits")]
    [InlineData(false, "The history of this machine holds no work")]
    public async Task FindAsync_OfWordsThatFitNothing_SaysWhichNothingItIs(bool holdsWork, string note)
    {
        History history = new(holdsWork ? [Work([])] : []);

        HistoryList found = (await new HistoryOperations(new LocalFiles(), history).FindAsync(new HistoryParameters { Words = "quince" }, CancellationToken.None)).Value!;

        Assert.StartsWith(note, found.Note, StringComparison.Ordinal);
    }

    private static PastWork Work(IReadOnlyList<WorkFile> files)
    {
        DrawingRequest request = new() { Prompt = "a lemon", Width = 16, Height = 16, Seeds = [1, 2, 3] };
        DrawingReport report = new()
        {
            Id = Guid.CreateVersion7(),
            State = DrawingState.Drawn,
            QueuedAhead = 0,
            Model = "flux2-klein-4b",
            Steps = 4,
            Urgency = request.Urgency,
            CreatedAt = DateTimeOffset.UtcNow,
            Pictures = [.. request.Seeds.Select((seed, index) => new DrawnPicture(index + 1, seed, 16, 16, 3))]
        };
        IReadOnlyList<WorkFile> sources = [.. Enumerable.Range(1, 2).Select(number => new WorkFile(number, $"photo-{number}.png", Guid.NewGuid().ToString("N")))];

        return new PastWork(HistoryEntry.Of(request, report), sources, files);
    }

    /// <summary>A history in which every picture was made by a work of its own; the search answers what it holds and nothing that fits the words.</summary>
    private sealed class History(IReadOnlyList<PastWork> held) : IWorkHistory
    {
        public void AddSources(Guid id, IReadOnlyList<WorkFile> sources) => throw new NotSupportedException();

        public void AddFile(Guid id, WorkFile file) => throw new NotSupportedException();

        public PastWork? Find(Guid id) => null;

        public PastWork? FindMaker(string hash, DateTimeOffset before, CancellationToken cancellationToken) => Work([new WorkFile(1, "made.png", hash)]);

        public IReadOnlyList<PastWork> Search(HistorySearch search, CancellationToken cancellationToken) =>
            search.Words.Count == 0 ? [.. held.Take(search.Most)] : [];
    }
}
