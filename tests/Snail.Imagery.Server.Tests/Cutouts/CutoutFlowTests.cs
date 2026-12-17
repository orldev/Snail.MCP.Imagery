using System.Net;
using SkiaSharp;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Tests.Cutouts;

/// <summary>A cutout from the asking to the removal, through the library every client uses; the cutting itself is held.</summary>
public sealed class CutoutFlowTests : IDisposable
{
    private static readonly CutoutRequest Lite = new() { Model = ServerFolder.BiRefNet.Name };

    private readonly ServerFolder _folder = new();

    private readonly byte[] _picture;

    public CutoutFlowTests()
    {
        _folder.InstallNetworks(ServerFolder.BiRefNet);
        _folder.InstallNetworks(ServerFolder.Sam);
        _picture = File.ReadAllBytes(_folder.WriteScene("scene.png", 64, 48, new SKRectI(16, 16, 32, 32)));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task CutOut_OfAPicture_ReportsWhatWasFoundAndForgetsThePicture()
    {
        HeldCutoutEngine cutter = new();
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { CutoutEngine = cutter };

        CutoutReport report = await server.Client().Cutouts.CutOutAsync(_picture, Lite);

        Assert.Equal((CutoutState.Cut, 64, 48, "held 1.0"), (report.State, report.Width, report.Height, report.Engine));
        Assert.Equal(new Silhouette(1, 0.5, null), Assert.Single(report.Silhouettes));
        Assert.Equal(ServerFolder.BiRefNet.Revision, report.Revision);
        Assert.NotNull(await server.Client().Cutouts.ReadSilhouetteAsync(report.Id, 1));
        Assert.Null(await server.Client().Cutouts.ReadSilhouetteAsync(report.Id, 2));
        Assert.Empty(FilesIn("sources"));
        Assert.Empty(FilesIn("arrivals"));
    }

    [Fact]
    public async Task CutOut_WithBoxes_TakesTheModelForBoxes()
    {
        HeldCutoutEngine cutter = new();
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { CutoutEngine = cutter };

        CutoutReport report = await server.Client().Cutouts.CutOutAsync(_picture, new CutoutRequest { Boxes = [new PictureBox(0.1, 0.2, 0.6, 0.7)] });

        Assert.Equal(ServerFolder.Sam.Name, report.Model);
        Assert.Equal(new PictureBox(0.1, 0.2, 0.6, 0.7), Assert.Single(cutter.Begun.Single().Boxes));
        Assert.Equal(2, cutter.Begun.Single().Networks.Count);
    }

    [Fact]
    public async Task CutOut_WithABoxInPixels_IsToldWhichBoxAndWhy()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { CutoutEngine = new HeldCutoutEngine() };
        CutoutRequest request = new() { Boxes = [new PictureBox(0.1, 0.2, 0.6, 0.7), new PictureBox(100, 100, 412, 400)] };

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().Cutouts.CutOutAsync(_picture, request));

        Assert.Equal(RefusalTypes.Arguments, refused.Refusal.Type);
        Assert.Equal("Box 2 is not a box in the picture: left 100, top 100, right 412, bottom 400.", refused.Refusal.Error);
    }

    [Fact]
    public async Task StartCutout_SentTwice_CutsOnce()
    {
        HeldCutoutEngine cutter = new();
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { CutoutEngine = cutter };
        Guid id = Guid.CreateVersion7();

        await server.Client().Cutouts.StartAsync(id, _picture, Lite);
        await Eventually.TrueAsync(() => server.Part<WorkStore>().CountIn(WorkState.Done) == 1);
        CutoutReport again = await server.Client().Cutouts.StartAsync(id, _picture, Lite);

        Assert.Equal(CutoutState.Cut, again.State);
        Assert.Single(cutter.Begun);
        Assert.Empty(FilesIn("arrivals"));
    }

    [Fact]
    public async Task StartCutout_AnotherPictureUnderTheSameId_IsAConflict()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { CutoutEngine = new HeldCutoutEngine() };
        Guid id = Guid.CreateVersion7();
        byte[] other = await File.ReadAllBytesAsync(_folder.WriteScene("other.png", 64, 48));
        await server.Client().Cutouts.StartAsync(id, _picture, Lite);

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().Cutouts.StartAsync(id, other, Lite));

        Assert.Equal((HttpStatusCode.Conflict, RefusalTypes.Conflict), (refused.StatusCode, refused.Refusal.Type));
    }

    /// <summary>One queue for both kinds: a cutout waits for the drawing before it.</summary>
    [Fact]
    public async Task Line_WithADrawingInIt_CutsAfterIt()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        HeldCutoutEngine cutter = new();
        await using HostedServer server = new(_folder, engine) { CutoutEngine = cutter };
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();
        await client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "a lemon" });
        await Eventually.TrueAsync(() => !engine.Begun.IsEmpty);

        CutoutReport waiting = await client.Cutouts.StartAsync(id, _picture, Lite);
        bool wasBegun = !cutter.Begun.IsEmpty;
        engine.LetGo();
        await Eventually.TrueAsync(() => server.Part<WorkStore>().CountIn(WorkState.Done) == 2);

        Assert.Equal((CutoutState.Waiting, 1, false), (waiting.State, waiting.Ahead, wasBegun));
        Assert.Equal(CutoutState.Cut, (await client.Cutouts.FindAsync(id))!.State);
    }

    [Fact]
    public async Task Find_UnderTheAddressOfTheOtherKind_KnowsNothing()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { CutoutEngine = new HeldCutoutEngine() };
        CutoutReport cutout = await server.Client().Cutouts.CutOutAsync(_picture, Lite);

        Assert.Null(await server.Client().Drawings.FindAsync(cutout.Id));
        Assert.False(await server.Client().Drawings.TryRemoveAsync(cutout.Id));
        Assert.Null(await server.Client(HostedServer.KeynexKey).Cutouts.FindAsync(cutout.Id));
        Assert.Equal(CutoutState.Cut, (await server.Client().Cutouts.FindAsync(cutout.Id))!.State);
    }

    [Fact]
    public async Task TryRemove_InTheMiddle_StopsTheCuttingAndDeletesThePicture()
    {
        HeldCutoutEngine cutter = new(isHolding: true);
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { CutoutEngine = cutter };
        Guid id = Guid.CreateVersion7();
        await server.Client().Cutouts.StartAsync(id, _picture, Lite);
        await Eventually.TrueAsync(() => !cutter.Begun.IsEmpty);

        Assert.True(await server.Client().Cutouts.TryRemoveAsync(id));
        await Eventually.TrueAsync(() => !cutter.Stopped.IsEmpty);
        await Eventually.TrueAsync(() => Directory.GetDirectories(Path.Combine(_folder.Data, "pictures")).Length == 0);

        Assert.Empty(FilesIn("sources"));
    }

    /// <summary>The picture waits on the disk with the queue, so a new start has something to cut.</summary>
    [Fact]
    public async Task Restart_InTheMiddleOfACutout_CutsItAgain()
    {
        Guid id = Guid.CreateVersion7();
        HeldCutoutEngine stopped = new(isHolding: true);

        await using (HostedServer first = new(_folder, new HeldDrawingEngine()) { CutoutEngine = stopped })
        {
            await first.Client().Cutouts.StartAsync(id, _picture, Lite);
            await Eventually.TrueAsync(() => !stopped.Begun.IsEmpty);
        }

        await using HostedServer second = new(_folder, new HeldDrawingEngine()) { CutoutEngine = new HeldCutoutEngine() };
        second.Client();
        await Eventually.TrueAsync(() => second.Part<WorkStore>().CountIn(WorkState.Done) == 1);

        Assert.Equal(CutoutState.Cut, (await second.Client().Cutouts.FindAsync(id))!.State);
    }

    [Fact]
    public async Task CutOut_WhenTheCutterFails_AnswersWithTheReason()
    {
        HeldCutoutEngine cutter = new() { Instead = new CutoutResult([], new ImageryRefusal("out of memory", null, RefusalTypes.Engine)) };
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { CutoutEngine = cutter };

        CutoutReport report = await server.Client().Cutouts.CutOutAsync(_picture, Lite);

        Assert.Equal((CutoutState.Failed, "out of memory"), (report.State, report.Failure!.Error));
        Assert.Empty(FilesIn("sources"));
    }

    [Fact]
    public async Task RemoveExpired_WithThingsNobodyKnows_DeletesThemAndKeepsWhatIsArriving()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { CutoutEngine = new HeldCutoutEngine() };
        server.Client();
        string stray = Path.Combine(_folder.Data, "sources", Guid.NewGuid().ToString("D"));
        string old = Path.Combine(_folder.Data, "arrivals", "old");
        string arriving = Path.Combine(_folder.Data, "arrivals", "new");

        foreach (string file in new[] { stray, old, arriving })
            await File.WriteAllTextAsync(file, "x");

        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-2));
        server.Part<WorkQueue>().RemoveExpired();

        Assert.Equal((false, false, true), (File.Exists(stray), File.Exists(old), File.Exists(arriving)));
    }

    private string[] FilesIn(string folder) => Directory.GetFiles(Path.Combine(_folder.Data, folder));
}
