using Microsoft.Extensions.Logging.Abstractions;
using Snail.MCP.Imagery.Adapters.Cache;
using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Application.Embeddings;
using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Tests;

/// <summary>What is remembered of pictures, and what is not taken for true any more.</summary>
public sealed class VectorCacheTests : IDisposable
{
    private static readonly EmbeddingModel Model = new("siglip", "r1");

    private static readonly LocalFiles Files = new();

    private readonly string _root = TestFolder.Create();

    private string Notes => Path.Combine(_root, "notes");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Recall_OfWhatWasRemembered_GivesTheSameNumbers()
    {
        string lemon = Picture("lemon.png");

        Memory().Remember([Made(lemon, 0.25f, -1)], Model);

        Assert.Equal([0.25f, -1], Memory().Recall([lemon], Model)[lemon].ToArray());
    }

    [Fact]
    public void Recall_OfAPictureThatChanged_KnowsNothingOfIt()
    {
        string lemon = Picture("lemon.png");
        string pear = Picture("pear.png");
        Memory().Remember([Made(lemon, 1), Made(pear, 2)], Model);
        File.SetLastWriteTimeUtc(lemon, DateTime.UtcNow.AddMinutes(1));

        Assert.Equal([pear], Memory().Recall([lemon, pear], Model).Keys);
    }

    /// <summary>Vectors of two revisions look alike and do not compare: nothing would show that the answer is wrong.</summary>
    [Fact]
    public void Recall_ForAnotherRevision_KnowsNothing()
    {
        string lemon = Picture("lemon.png");
        Memory().Remember([Made(lemon, 1)], Model);

        Assert.Empty(Memory().Recall([lemon], Model with { Revision = "r2" }));
        Assert.Empty(Memory().Recall([lemon], Model with { Name = "other" }));
    }

    [Fact]
    public void Remember_MoreOfAFolder_KeepsWhatIsThereAndForgetsWhatIsGone()
    {
        string lemon = Picture("lemon.png");
        string pear = Picture("pear.png");
        string plum = Picture("plum.png");
        Memory().Remember([Made(lemon, 1), Made(pear, 2)], Model);
        File.Delete(pear);

        Memory().Remember([Made(plum, 3)], Model);

        Assert.Equal([lemon, plum], Memory().Recall([lemon, plum], Model).Keys.Order(StringComparer.Ordinal));
        Assert.DoesNotContain("pear", File.ReadAllText(Assert.Single(Directory.GetFiles(Notes))), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{\"folder\":")]
    [InlineData("{\"folder\":\"/\",\"model\":\"m\",\"revision\":\"r\",\"pictures\":null}")]
    public void Recall_FromADamagedFile_KnowsNothingAndIsMendedByTheNextVectors(string damaged)
    {
        string lemon = Picture("lemon.png");
        Memory().Remember([Made(lemon, 1)], Model);
        File.WriteAllText(Assert.Single(Directory.GetFiles(Notes)), damaged);

        Assert.Empty(Memory().Recall([lemon], Model));

        Memory().Remember([Made(lemon, 1)], Model);

        Assert.Single(Memory().Recall([lemon], Model));
    }

    /// <summary>A memory nobody prunes grows by every folder ever looked into.</summary>
    [Fact]
    public void Recall_LongAfterAFolderWasLookedInto_ForgetsIt()
    {
        string old = Picture("old/lemon.png");
        string used = Picture("used/pear.png");
        Memory().Remember([Made(old, 1), Made(used, 2)], Model);
        LaterMemory(VectorCache.Kept - TimeSpan.FromDays(1)).Recall([used], Model);

        LaterMemory(VectorCache.Kept + TimeSpan.FromDays(1)).Recall([used], Model);

        Assert.Single(Directory.GetFiles(Notes));
        Assert.Equal([used], Memory().Recall([old, used], Model).Keys);
    }

    /// <summary>A large folder takes minutes, and a window is closed in seconds.</summary>
    [Fact]
    public async Task Of_StoppedHalfWay_GoesOnFromThereTheNextTime()
    {
        int batch = EmbeddingLimits.MaxPictures;
        string[] files = [.. Enumerable.Range(100, batch + 5).Select(number => Picture($"{number}.png"))];
        PictureEmbedder embedder = new(Memory(), Files);

        await Assert.ThrowsAsync<OperationCanceledException>(() => embedder.OfAsync(new CountingEmbeddings { MaxBatches = 1 }, files, Model, new Progress<JobProgress>(), CancellationToken.None));

        EmbeddedPictures finished = await embedder.OfAsync(new CountingEmbeddings(), files, Model, new Progress<JobProgress>(), CancellationToken.None);

        Assert.Equal(5, finished.Sent);
        Assert.Equal(files, finished.Vectors.Select(picture => picture.File));
    }

    private static VersionedVector Made(string file, params float[] vector) => new(file, Files.VersionOf(file)!.Value, vector);

    private string Picture(string name)
    {
        string file = Path.Combine(_root, "pictures", name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, name);

        return file;
    }

    private VectorCache Memory() => LaterMemory(TimeSpan.Zero);

    private VectorCache LaterMemory(TimeSpan later) => new(Notes, Files, new LaterTime(later), NullLogger<VectorCache>.Instance);

    private sealed class LaterTime(TimeSpan later) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + later;
    }

    /// <summary>A server that is left in the middle once it has made as many batches as it may.</summary>
    private sealed class CountingEmbeddings : IEmbeddings
    {
        private int _batches;

        public int MaxBatches { get; init; } = int.MaxValue;

        public Task<EmbeddingReport> EmbedAsync(IReadOnlyList<ReadOnlyMemory<byte>> pictures, EmbeddingRequest? request = null, CancellationToken cancellationToken = default)
        {
            if (++_batches > MaxBatches)
                throw new OperationCanceledException();

            EmbeddingReport report = new()
            {
                Model = Model.Name,
                Revision = Model.Revision,
                Engine = "none",
                Dimensions = 1,
                Embeddings = [.. Enumerable.Range(1, pictures.Count).Select(number => new Embedding { Number = number, Vector = new float[] { 1 } })]
            };

            return Task.FromResult(report);
        }

        public Task<EmbeddingReport> EmbedTextAsync(TextEmbeddingRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
