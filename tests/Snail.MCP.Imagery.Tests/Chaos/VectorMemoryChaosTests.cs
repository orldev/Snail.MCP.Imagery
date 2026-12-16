using Microsoft.Extensions.Logging.Abstractions;
using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Adapters.Memory;
using Snail.MCP.Imagery.Application.Embeddings;
using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Tests.Chaos;

/// <summary>The memory of vectors under many hands and with broken files.</summary>
public sealed class VectorMemoryChaosTests : IDisposable
{
    private static readonly VectorMaker Maker = new("siglip", "r1");

    private static readonly LocalFiles Files = new();

    private readonly string _root = TestFolder.Create();

    private string Notes => Path.Combine(_root, "notes");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>Breaks a search with a file that is JSON and lacks a member, as one of another version would: a failure of the memory is to cost the work and never the call.</summary>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"folder\":\"/\",\"model\":\"m\",\"revision\":\"r\"}")]
    public void Recall_FromAFileThatLacksAMember_KnowsNothing(string damaged)
    {
        string lemon = Picture("lemon.png");
        Memory().Remember([Made(lemon)], Maker);
        File.WriteAllText(Assert.Single(Directory.GetFiles(Notes)), damaged);

        Assert.Empty(Memory().Recall([lemon], Maker));
    }

    /// <summary>Breaks a search with a picture remembered without its vector: an empty one is like nothing, and the picture is never found again.</summary>
    [Fact]
    public void Recall_OfAPictureWithoutItsVector_KnowsNothingOfIt()
    {
        string lemon = Picture("lemon.png");
        Memory().Remember([Made(lemon)], Maker);
        string note = Assert.Single(Directory.GetFiles(Notes));
        File.WriteAllText(note, File.ReadAllText(note).Replace("\"vector\"", "\"numbers\"", StringComparison.Ordinal));

        Assert.Empty(Memory().Recall([lemon], Maker));
    }

    /// <summary>Breaks the memory with searches of one folder side by side in one server: each reads the file, adds its own and writes it whole.</summary>
    [Fact]
    public void Remember_OneFolderFromManyThreads_KeepsEverything()
    {
        string[] files = [.. Enumerable.Range(0, 64).Select(number => Picture($"{number}.png"))];
        VectorMemory memory = Memory();

        Parallel.ForEach(files, file => memory.Remember([Made(file)], Maker));

        Assert.Equal(files.Length, memory.Recall(files, Maker).Count);
    }

    /// <summary>Kills the server far into a large folder, where nothing of its ending runs: what was made by then is to lie on the disk already.</summary>
    [Fact]
    public async Task Of_FarIntoALargeFolder_HasRememberedWhatItMade()
    {
        string[] files = [.. Enumerable.Range(0, 600).Select(number => Picture($"{number:D4}.png"))];
        WatchingEmbeddings server = new(() => Directory.Exists(Notes));

        await new PictureVectors(Memory(), Files).OfAsync(server, files, Maker, new Progress<JobProgress>(), CancellationToken.None);

        Assert.True(server.WasTrueBeforeTheLast);
    }

    private static StampedVector Made(string file) => new(file, Files.StampOf(file)!.Value, new float[] { 1, 2 });

    private VectorMemory Memory() => new(Notes, Files, TimeProvider.System, NullLogger<VectorMemory>.Instance);

    private string Picture(string name)
    {
        string file = Path.Combine(_root, name);
        File.WriteAllText(file, name);

        return file;
    }

    /// <summary>A server that looks at something each time it is asked.</summary>
    private sealed class WatchingEmbeddings(Func<bool> look) : IEmbeddings
    {
        public bool WasTrueBeforeTheLast { get; private set; }

        public Task<EmbeddingReport> EmbedAsync(IReadOnlyList<ReadOnlyMemory<byte>> pictures, EmbeddingRequest? request = null, CancellationToken cancellationToken = default)
        {
            WasTrueBeforeTheLast = look();

            EmbeddingReport report = new()
            {
                Model = Maker.Model,
                Revision = Maker.Revision,
                Engine = "none",
                Dimensions = 1,
                Embeddings = [.. Enumerable.Range(1, pictures.Count).Select(number => new Embedding { Number = number, Vector = new float[] { 1 } })]
            };

            return Task.FromResult(report);
        }

        public Task<EmbeddingReport> EmbedTextAsync(TextEmbeddingRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
