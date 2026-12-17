using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Adapters.History;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Batches;
using Snail.MCP.Imagery.Application.Drawings;
using Snail.MCP.Imagery.Domain.Batches;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Embeddings;
using Snail.Toolkit.Imagery.Enlargements;
using Snail.Toolkit.Imagery.History;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Tests.Chaos;

/// <summary>Lists of drawings that are broken off, changed and asked for again.</summary>
public sealed class DrawingBatchChaosTests : IDisposable
{
    private readonly string _root = TestFolder.Create();

    private string Folder => Path.Combine(_root, "drawn");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>Loses the server in the middle: the seeds were picked at random, so only the history can say what is done.</summary>
    [Fact]
    public async Task Draw_WhenTheServerIsLost_EndsAtOnceAndGoesOnLater()
    {
        WantedDrawing[] wanted = [.. Enumerable.Range(1, 20).Select(number => new WantedDrawing($"drawing {number}", $"prompt {number}"))];

        Answer<BatchResult<BatchedDrawing>> stopped = await DrawAsync(new DrawingServer(History()) { LostAfter = 7 }, wanted);
        int kept = Directory.GetFiles(Folder).Length;
        BatchResult<BatchedDrawing> result = (await DrawAsync(new DrawingServer(History()), wanted)).Value!;

        Assert.Equal("unreachable", stopped.Type);
        Assert.Equal((20 - kept, kept), (result.Made, result.Skipped));
        Assert.Equal(20, Directory.GetFiles(Folder).Length);
    }

    /// <summary>Loses the server between two pictures of one drawing: the first lies on the disk, and the answer is to say so.</summary>
    [Fact]
    public async Task Draw_WhenTheServerIsLostWithinADrawing_NamesWhatItSaved()
    {
        Answer<BatchResult<BatchedDrawing>> stopped = await DrawAsync(new DrawingServer(History()) { LostFromPicture = 2 }, [new WantedDrawing("lemon", "a lemon", Count: 2)]);

        Assert.Equal([Path.Combine(Folder, "lemon.png")], Refusals.SavedIn(stopped.Details));
    }

    /// <summary>Changes one thing at a time between two calls: what was asked for differently is drawn, and what is there stays.</summary>
    [Fact]
    public async Task Draw_AskedForAgainWithChanges_DrawsOnlyWhatDiffers()
    {
        WantedDrawing lemon = new("lemon", "a lemon");
        await DrawAsync(lemon);

        Assert.Equal((0, 1), await DrawAsync(lemon));
        Assert.Equal((1, 0), await DrawAsync(lemon with { Prompt = "a ripe lemon" }));
        Assert.Equal((1, 0), await DrawAsync(lemon with { Width = 512 }));
        Assert.Equal((1, 0), await DrawAsync(lemon with { Count = 2 }));
        Assert.Equal((1, 0), await DrawAsync(lemon with { Seeds = [7] }));
        Assert.Equal((0, 1), await DrawAsync(lemon with { Seeds = [7] }));
        Assert.Equal((1, 0), await DrawAsync(lemon with { Name = "lime" }));
        Assert.Equal((0, 1), await DrawAsync(lemon));
    }

    /// <summary>Takes one of two variants away: the drawing is whole or it is not there.</summary>
    [Fact]
    public async Task Draw_WithAVariantDeleted_DrawsItAnew()
    {
        WantedDrawing lemon = new("lemon", "a lemon", Count: 2);
        await DrawAsync(lemon);

        File.Delete(Path.Combine(Folder, "lemon-2.png"));

        Assert.Equal((1, 0), await DrawAsync(lemon));
    }

    /// <summary>Gives two drawings one prompt and names that look like variants of each other: each has to know its own.</summary>
    [Fact]
    public async Task Draw_TwoOfOnePromptWithNamesAlike_FindsEachItsOwn()
    {
        WantedDrawing[] wanted = [new("lemon", "a lemon"), new("lemon-2", "a lemon")];
        await DrawAsync(new DrawingServer(History()), wanted);

        BatchResult<BatchedDrawing> again = (await DrawAsync(new DrawingServer(History()), wanted)).Value!;

        Assert.Equal(2, again.Skipped);
        Assert.Equal(["lemon.png", "lemon-2.png"], again.Done.Select(drawing => Path.GetFileName(drawing.Pictures[0].File)));

        File.Delete(Path.Combine(Folder, "lemon.png"));
        BatchResult<BatchedDrawing> restored = (await DrawAsync(new DrawingServer(History()), wanted)).Value!;

        Assert.Equal((1, 1), (restored.Made, restored.Skipped));
        Assert.True(File.Exists(Path.Combine(Folder, "lemon.png")));
    }

    private async Task<(int Made, int Skipped)> DrawAsync(WantedDrawing wanted)
    {
        BatchResult<BatchedDrawing> result = (await DrawAsync(new DrawingServer(History()), [wanted])).Value!;

        return (result.Made, result.Skipped);
    }

    private async Task<Answer<BatchResult<BatchedDrawing>>> DrawAsync(DrawingServer server, WantedDrawing[] wanted)
    {
        LocalFiles files = new();
        HistoryStore history = History();
        DrawingBatchJobs batches = new(files, history, new DrawingJobs(files, history, server), server);

        Assert.True(batches.Of(new DrawingBatchParameters(wanted, Folder) { Width = 1024, Height = 1024 }).TryGet(out var work));

        return await work.RunAsync(new Progress<JobProgress>(), CancellationToken.None);
    }

    private HistoryStore History() => new(Path.Combine(_root, "history"), NullLogger<HistoryStore>.Instance);

    /// <summary>An Imagery server that draws at once, and writes each drawing into the history as the client of the real one does.</summary>
    private sealed class DrawingServer(IHistoryStore history) : IImageryClient, IDrawings
    {
        private int _asked;

        public int LostAfter { get; init; } = int.MaxValue;

        public int LostFromPicture { get; init; } = int.MaxValue;

        public IDrawings Drawings => this;

        public ICutouts Cutouts => throw new NotSupportedException();

        public IEnlargements Enlargements => throw new NotSupportedException();

        public IEmbeddings Embeddings => throw new NotSupportedException();

        public IModels Models => null!;

        public Task<ImageryStatus> GetStatusAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public async Task<DrawingReport> DrawAsync(DrawingRequest request, IProgress<DrawingReport>? progress = null, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _asked) > LostAfter)
                throw new HttpRequestException("connection refused");

            await Task.Delay(5, cancellationToken);
            DrawingReport report = new()
            {
                Id = Guid.CreateVersion7(),
                State = DrawingState.Drawn,
                QueuedAhead = 0,
                Model = "flux2-klein-4b",
                Steps = 4,
                Urgency = request.Urgency,
                CreatedAt = DateTimeOffset.UtcNow,
                Pictures = [.. request.Seeds.Select((seed, index) => new DrawnPicture(index + 1, seed, request.Width!.Value, request.Height!.Value, 3))]
            };

            await history.AddAsync(HistoryEntry.Of(request, report), cancellationToken);

            return report;
        }

        public Task<byte[]?> ReadPictureAsync(Guid id, int number, PictureVariant variant = PictureVariant.Original, CancellationToken cancellationToken = default) =>
            number >= LostFromPicture ? throw new HttpRequestException("connection reset") : Task.FromResult<byte[]?>(Encoding.UTF8.GetBytes($"{id} {number}"));

        public Task<bool> TryRemoveAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<DrawingReport> StartAsync(Guid id, DrawingRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<DrawingReport> EditAsync(IReadOnlyList<ReadOnlyMemory<byte>> photos, DrawingRequest request, IProgress<DrawingReport>? progress = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<DrawingReport> StartEditingAsync(Guid id, IReadOnlyList<ReadOnlyMemory<byte>> photos, DrawingRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<DrawingReport?> FindAsync(Guid id, TimeSpan wait = default, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
