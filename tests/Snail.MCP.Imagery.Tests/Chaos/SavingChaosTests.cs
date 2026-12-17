using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Adapters.History;
using Snail.MCP.Imagery.Application.Cutouts;
using Snail.MCP.Imagery.Application.Drawings;
using Snail.MCP.Imagery.Tools;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Embeddings;
using Snail.Toolkit.Imagery.Enlargements;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Tests.Chaos;

/// <summary>Finished pictures on their way to the disk.</summary>
public sealed class SavingChaosTests : IDisposable
{
    private readonly string _root = TestFolder.Create();

    public void Dispose()
    {
        File.SetUnixFileMode(_root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Directory.Delete(_root, recursive: true);
    }

    /// <summary>Breaks the writing in the middle: what is left under the name somebody chose looks like the picture and does not open.</summary>
    [Fact]
    public async Task Write_StoppedHalfWay_LeavesNoFile()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => NewFile.WriteAsync(Path.Combine(_root, "lemon.png"), new byte[1000], new CancellationToken(canceled: true)));

        Assert.Empty(Directory.GetFiles(_root));
    }

    /// <summary>Names a folder that is there and takes no files: the call is to be refused before minutes of drawing and not after them.</summary>
    [Fact]
    public async Task Generate_IntoAFolderThatTakesNoFiles_IsRefusedBeforeItIsDrawn()
    {
        File.SetUnixFileMode(_root, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        BreakingServer server = new();

        CallToolResult answer = await Drawing(server).GenerateAsync("a lemon", Path.Combine(_root, "lemon.png"));

        Assert.Equal(0, server.Drawn);
        Assert.Equal("arguments", answer.Type());
    }

    /// <summary>Breaks the connection between two pictures: the first one lies on the disk, and the answer is to say so.</summary>
    [Fact]
    public async Task Generate_WhenTheServerIsLostAfterTheFirstPicture_SaysWhichWereSaved()
    {
        string file = Path.Combine(_root, "lemon.png");

        CallToolResult answer = await Drawing(new BreakingServer { LostFrom = 2 }).GenerateAsync("a lemon", file, count: 2);

        Assert.True(File.Exists(file));
        Assert.False(answer.IsOk());
        Assert.Contains("lemon.png", answer.Text(), StringComparison.Ordinal);
    }

    /// <summary>Breaks the connection between two things cut out of one picture: the first lies on the disk, and the answer is to say so.</summary>
    [Fact]
    public async Task RemoveBackground_WhenTheServerIsLostAfterTheFirstThing_SaysWhichWereSaved()
    {
        string scene = Path.Combine(_root, "scene.png");
        string file = Path.Combine(_root, "cup.png");
        await File.WriteAllBytesAsync(scene, [1, 2, 3]);
        CutoutTools tools = new(new Jobs("imagery"), new CutoutJobs(new LocalFiles(), History(), new BreakingServer { LostFrom = 2 }));

        CallToolResult answer = await tools.RemoveBackgroundAsync(scene, file, [new PictureBox(0, 0, 0.5, 1), new PictureBox(0.5, 0, 1, 1)]);

        Assert.True(File.Exists(file));
        Assert.False(answer.IsOk());
        Assert.Contains("cup.png", answer.Text(), StringComparison.Ordinal);
    }

    /// <summary>Tries the longest wait an integer holds.</summary>
    [Fact]
    public async Task Generate_WithTheLongestWait_AnswersWhenItIsDrawn()
    {
        CallToolResult answer = await Drawing(new BreakingServer()).GenerateAsync("a lemon", Path.Combine(_root, "lemon.png"), wait: int.MaxValue);

        Assert.True(answer.IsOk(), answer.Text());
    }

    private PictureTools Drawing(BreakingServer server) => new(new Jobs("imagery"), new DrawingJobs(new LocalFiles(), History(), server));

    private HistoryStore History() => new(Path.Combine(_root, "history"), NullLogger<HistoryStore>.Instance);

    /// <summary>An Imagery server that draws at once and is lost from a picture on.</summary>
    private sealed class BreakingServer : IImageryClient, IDrawings, ICutouts
    {
        public int LostFrom { get; init; } = int.MaxValue;

        public int Drawn { get; private set; }

        public IDrawings Drawings => this;

        public ICutouts Cutouts => this;

        public IEnlargements Enlargements => throw new NotSupportedException();

        public IEmbeddings Embeddings => throw new NotSupportedException();

        public IModels Models => throw new NotSupportedException();

        public Task<ImageryStatus> GetStatusAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public async Task<DrawingReport> DrawAsync(DrawingRequest request, IProgress<DrawingReport>? progress = null, CancellationToken cancellationToken = default)
        {
            await Task.Delay(50, cancellationToken);
            Drawn++;

            return new DrawingReport
            {
                Id = Guid.CreateVersion7(),
                State = DrawingState.Drawn,
                Ahead = 0,
                Model = "flux2-klein-4b",
                Steps = 4,
                Urgency = request.Urgency,
                AskedAt = DateTimeOffset.UtcNow,
                Pictures = [.. request.Seeds.Select((seed, index) => new DrawnPicture(index + 1, seed, 16, 16, 3))]
            };
        }

        public Task<byte[]?> ReadPictureAsync(Guid id, int number, PictureVariant form = PictureVariant.Original, CancellationToken cancellationToken = default) =>
            number >= LostFrom ? throw new HttpRequestException("connection reset") : Task.FromResult<byte[]?>([1, 2, 3]);

        public Task<bool> TryRemoveAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<DrawingReport> StartAsync(Guid id, DrawingRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<DrawingReport> EditAsync(IReadOnlyList<ReadOnlyMemory<byte>> photos, DrawingRequest request, IProgress<DrawingReport>? progress = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<DrawingReport> StartEditingAsync(Guid id, IReadOnlyList<ReadOnlyMemory<byte>> photos, DrawingRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<DrawingReport?> FindAsync(Guid id, TimeSpan wait = default, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<CutoutReport> CutOutAsync(ReadOnlyMemory<byte> picture, CutoutRequest? request = null, IProgress<CutoutReport>? progress = null, CancellationToken cancellationToken = default)
        {
            CutoutReport report = new()
            {
                Id = Guid.CreateVersion7(),
                State = CutoutState.Cut,
                Model = "sam-vit-b",
                Urgency = Urgency.Normal,
                Width = 16,
                Height = 16,
                AskedAt = DateTimeOffset.UtcNow,
                Silhouettes = [.. request!.Boxes.Select((_, index) => new Silhouette(index + 1, 0.5, 0.9))]
            };

            return Task.FromResult(report);
        }

        public Task<byte[]?> ReadSilhouetteAsync(Guid id, int number, SilhouetteVariant form = SilhouetteVariant.Cutout, CancellationToken cancellationToken = default) =>
            ReadPictureAsync(id, number, PictureVariant.Original, cancellationToken);

        Task<CutoutReport> ICutouts.StartAsync(Guid id, ReadOnlyMemory<byte> picture, CutoutRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<CutoutReport?> ICutouts.FindAsync(Guid id, TimeSpan wait, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
