using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Adapters.History;
using Snail.MCP.Imagery.Application.Batches;
using Snail.MCP.Imagery.Application.Cutouts;
using Snail.MCP.Imagery.Application.Enlargements;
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

/// <summary>Batches that meet broken pictures, a lost server and an impatient person.</summary>
public sealed class BatchChaosTests : IDisposable
{
    private const string Broken = "broken";

    private readonly string _root = TestFolder.Create();

    private string Source => Path.Combine(_root, "source");

    private string Results => Path.Combine(_root, "results");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>Puts broken pictures among good ones, and watches that the server is never asked for more than a few at once.</summary>
    [Fact]
    public async Task Cut_WithBrokenPicturesAmongThem_DoesAllTheOthersAFewAtATime()
    {
        Write(40, number => number % 10 == 0 ? Broken : $"picture {number}");
        CuttingServer server = new(History());

        BatchResult<BatchedPicture> result = (await CutAsync(server)).Value!;

        Assert.Equal((36, 4), (result.Made, result.FailedInAll));
        Assert.Equal(36, Directory.GetFiles(Results).Length);
        Assert.InRange(server.MostTogether, 2, 3);
    }

    /// <summary>Loses the server in the middle: waiting it out for each of the rest would take hours, and what is done must not be done twice.</summary>
    [Fact]
    public async Task Cut_WhenTheServerIsLost_EndsAtOnceAndGoesOnLater()
    {
        Write(30, number => $"picture {number}");
        CuttingServer lost = new(History()) { LostAfter = 10 };
        CuttingServer found = new(History());

        Answer<BatchResult<BatchedPicture>> stopped = await CutAsync(lost);
        int kept = Directory.GetFiles(Results).Length;
        BatchResult<BatchedPicture> result = (await CutAsync(found)).Value!;

        Assert.Equal("unreachable", stopped.Type);
        Assert.Equal(kept, stopped.Details!["done"]!.GetValue<int>());
        Assert.InRange(lost.Asked, 11, 13);
        Assert.Equal((30 - kept, kept), (result.Made, result.Skipped));
        Assert.Equal(30, Directory.GetFiles(Results).Length);
    }

    /// <summary>Stops the batch after a few pictures, as imagery_cancel does.</summary>
    [Fact]
    public async Task Cut_Cancelled_KeepsWhatIsDoneAndGoesOnLater()
    {
        Write(30, number => $"picture {number}");
        using CancellationTokenSource impatient = new();
        CuttingServer server = new(History()) { OnAsked = asked => { if (asked == 10) impatient.Cancel(); } };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CutAsync(server, impatient.Token));
        int kept = Directory.GetFiles(Results).Length;
        BatchResult<BatchedPicture> result = (await CutAsync(new CuttingServer(History()))).Value!;

        Assert.InRange(kept, 1, 12);
        Assert.Equal((30 - kept, kept), (result.Made, result.Skipped));
    }

    /// <summary>A caller that goes on to use the results must not take an empty folder for a success.</summary>
    [Fact]
    public async Task Cut_OfNothingButBrokenPictures_Fails()
    {
        Write(5, _ => Broken);

        Answer<BatchResult<BatchedPicture>> answer = await CutAsync(new CuttingServer(History()));

        Assert.Equal("arguments", answer.Type);
        Assert.Contains("None of the 5 is done", answer.Error, StringComparison.Ordinal);
    }

    /// <summary>Two pictures that differ in their extension alone want the same name.</summary>
    [Fact]
    public async Task Cut_OfTwoPicturesWithOneName_KeepsBothAndKnowsEachAgain()
    {
        Directory.CreateDirectory(Source);
        await File.WriteAllTextAsync(Path.Combine(Source, "lemon.jpg"), "a photo");
        await File.WriteAllTextAsync(Path.Combine(Source, "lemon.png"), "a drawing");

        BatchResult<BatchedPicture> first = (await CutAsync(new CuttingServer(History()))).Value!;
        BatchResult<BatchedPicture> again = (await CutAsync(new CuttingServer(History()))).Value!;

        Assert.Equal(["a drawing", "a photo"], Directory.GetFiles(Results).Select(File.ReadAllText).Order(StringComparer.Ordinal));
        Assert.Equal(first.Done.Select(picture => (picture.Picture, picture.File)), again.Done.Select(picture => (picture.Picture, picture.File)));
        Assert.Equal(2, again.Skipped);
    }

    /// <summary>Names a folder by mistake that holds more than anybody waits for.</summary>
    [Fact]
    public async Task Cut_OfMoreThanABatchHolds_IsRefusedBeforeAnythingIsSent()
    {
        Write(BatchLimits.MaxPictures + 1, number => $"{number}");
        CuttingServer server = new(History());

        Answer<BatchResult<BatchedPicture>> answer = await CutAsync(server);

        Assert.Equal(("arguments", 0), (answer.Type, server.Asked));
    }

    private void Write(int count, Func<int, string> contentOf)
    {
        Directory.CreateDirectory(Source);

        for (int number = 1; number <= count; number++)
            File.WriteAllText(Path.Combine(Source, $"{number:0000}.png"), contentOf(number));
    }

    private HistoryStore History() => new(Path.Combine(_root, "history"), NullLogger<HistoryStore>.Instance);

    private async Task<Answer<BatchResult<BatchedPicture>>> CutAsync(CuttingServer server, CancellationToken cancellationToken = default)
    {
        LocalFiles files = new();
        HistoryStore history = History();
        BatchJobs batches = new(files, history, new CutoutJobs(files, history, server), new EnlargementJobs(files, history, server), server);

        Assert.True(batches.Of(new CutoutBatchParameters([Source], Results)).TryGet(out var work));

        return await work.RunAsync(new Progress<JobProgress>(), cancellationToken);
    }

    /// <summary>An Imagery server that gives every picture back as its own cutout, and writes it into the history as the client of the real one does.</summary>
    private sealed class CuttingServer(IHistoryStore history) : IImageryClient, ICutouts
    {
        private readonly Dictionary<Guid, byte[]> _cut = [];

        private readonly Lock _gate = new();

        private int _asked;

        private int _together;

        public int LostAfter { get; init; } = int.MaxValue;

        public Action<int> OnAsked { get; init; } = _ => { };

        public int Asked => _asked;

        public int MostTogether { get; private set; }

        public ICutouts Cutouts => this;

        public IDrawings Drawings => throw new NotSupportedException();

        public IEnlargements Enlargements => throw new NotSupportedException();

        public IEmbeddings Embeddings => throw new NotSupportedException();

        public IModels Models => null!;

        public Task<ImageryStatus> GetStatusAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public async Task<CutoutReport> CutOutAsync(ReadOnlyMemory<byte> picture, CutoutRequest? request = null, IProgress<CutoutReport>? progress = null, CancellationToken cancellationToken = default)
        {
            int asked = Interlocked.Increment(ref _asked);
            OnAsked(asked);

            if (asked > LostAfter)
                throw new HttpRequestException("connection refused");

            lock (_gate)
                MostTogether = Math.Max(MostTogether, ++_together);

            await Task.Delay(10, cancellationToken).ContinueWith(_ => Interlocked.Decrement(ref _together), TaskScheduler.Default);
            cancellationToken.ThrowIfCancellationRequested();

            if (Encoding.UTF8.GetString(picture.Span) == Broken)
                throw new ImageryException(HttpStatusCode.BadRequest, new ImageryRefusal("The picture cannot be read.", "Send another.", RefusalTypes.Arguments));

            CutoutReport report = new()
            {
                Id = Guid.CreateVersion7(),
                State = CutoutState.Cut,
                Model = "birefnet",
                Urgency = request!.Urgency,
                Width = 16,
                Height = 16,
                AskedAt = DateTimeOffset.UtcNow,
                Silhouettes = [new Silhouette(1, 0.5, 0.9)]
            };

            lock (_gate)
                _cut[report.Id] = picture.ToArray();

            await history.AddAsync(HistoryEntry.Of(request, report), cancellationToken);

            return report;
        }

        public Task<byte[]?> ReadSilhouetteAsync(Guid id, int number, SilhouetteVariant variant = SilhouetteVariant.Cutout, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                return Task.FromResult<byte[]?>(_cut[id]);
        }

        public Task<bool> TryRemoveAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<CutoutReport> StartAsync(Guid id, ReadOnlyMemory<byte> picture, CutoutRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<CutoutReport?> FindAsync(Guid id, TimeSpan wait = default, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
