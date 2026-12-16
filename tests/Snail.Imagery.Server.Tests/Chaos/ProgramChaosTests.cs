using System.Diagnostics;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.HuggingFace;
using Snail.Imagery.Server.Adapters.Mflux;
using Snail.Imagery.Server.Application;
using Snail.Imagery.Server.Application.Drawings;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Tests.Chaos;

/// <summary>Programs and limits that do not behave.</summary>
public sealed class ProgramChaosTests : IDisposable
{
    private static readonly TimeSpan Enough = TimeSpan.FromSeconds(5);

    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>
    /// Breaks the time limit with a program that ended and left a child holding its output: the kill finds no tree, and the
    /// wait for the end of the output knows no limit, so the queue stands for as long as the child lives.
    /// </summary>
    [Fact]
    public async Task Draw_CancelledAfterMfluxLeftAChildBehind_EndsAtOnce()
    {
        string pictures = Directory.CreateDirectory(Path.Combine(_folder.Root, "pictures")).FullName;
        _folder.WriteProgram("mflux-generate-flux2", "sleep 15 & exit 0");
        IOptions<ServerSettings> settings = Options.Create(new ServerSettings { ProgramsFolder = _folder.Programs, ModelsFolder = _folder.Models });
        MfluxEngine engine = new(settings, new ModelStorage(settings));
        using CancellationTokenSource limit = new(TimeSpan.FromSeconds(1));
        long since = Stopwatch.GetTimestamp();

        await Record.ExceptionAsync(() => engine.DrawAsync(new DrawingInstructions("a lemon", ServerFolder.Flux, 640, 256, 4, [3]), pictures, limit.Token));

        Assert.InRange(Stopwatch.GetElapsedTime(since), TimeSpan.Zero, Enough);
    }

    /// <summary>
    /// Breaks the limit of a work with the most the rules let a client ask for: eight pictures get the time of one, though a
    /// drawing from photos gets its time for each.
    /// </summary>
    [Fact]
    public void LimitOf_EightPicturesFromWords_IsLongerThanOfOne()
    {
        IOptions<ServerSettings> settings = Options.Create(new ServerSettings { DataFolder = _folder.Data });
        using MemoryGate gate = new(TimeProvider.System);
        DrawingHandler handler = new(new HeldDrawingEngine(), null!, gate, settings);

        Assert.True(handler.LimitOf(TaskOf(8)) > handler.LimitOf(TaskOf(1)), $"8 pictures: {handler.LimitOf(TaskOf(8))}, 1 picture: {handler.LimitOf(TaskOf(1))}");
    }

    /// <summary>Tries a box that passes the rules as doubles and has no width left once it is made of floats.</summary>
    [Fact]
    public async Task CutOut_ByABoxThinnerThanAFloat_FindsNothingAndDoesNotFail()
    {
        _folder.InstallNetworks(ServerFolder.Sam);
        byte[] scene = await File.ReadAllBytesAsync(_folder.WriteScene("scene.png", 400, 300, new SkiaSharp.SKRectI(50, 50, 150, 150)));
        using HostedServer server = new(_folder, new HeldDrawingEngine());

        CutoutReport report = await server.Client().Cutouts.CutOutAsync(scene, new CutoutRequest { Boxes = [new PictureBox(0.5, 0.2, 0.5 + 1e-12, 0.2 + 1e-12)] });

        Assert.Null(report.Failure);
        Assert.Empty(report.Silhouettes);
    }

    /// <summary>Tries to lose the only place in memory by entering and giving up at the same moment.</summary>
    [Fact]
    public async Task MemoryRoom_EnteredAndGivenUpAtOnceByMany_KeepsItsPlace()
    {
        using MemoryGate gate = new(TimeProvider.System);

        await Parallel.ForAsync(0, 3000, async (index, _) =>
        {
            using CancellationTokenSource source = new(TimeSpan.FromMilliseconds(index % 3));

            try
            {
                using IDisposable? stay = await gate.TryEnterAsync(TimeSpan.FromMilliseconds(1 + (index % 2)), source.Token);
                await Task.Yield();
            }
            catch (OperationCanceledException)
            {
                return;
            }
        });

        using IDisposable? last = await gate.TryEnterAsync(TimeSpan.FromSeconds(2), CancellationToken.None);

        Assert.NotNull(last);
        Assert.Null(await gate.TryEnterAsync(TimeSpan.FromMilliseconds(50), CancellationToken.None));
    }

    private static DrawingTask TaskOf(int count) => new(new DrawingRequest { Prompt = "a lemon" }, 4, [.. Enumerable.Range(1, count)]);
}
