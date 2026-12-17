using SkiaSharp;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.Imagery.Server.Tests.Queue;

/// <summary>Urgent work against work that takes minutes: a customer of one project does not wait for a trial of another.</summary>
public sealed class UrgentWorkTests : IDisposable
{
    private static readonly DrawingRequest Slow = new() { Prompt = "edit" };

    private readonly ServerFolder _folder = new();

    private readonly byte[] _picture;

    public UrgentWorkTests()
    {
        _folder.InstallModel(ServerFolder.SeedVr);
        _folder.InstallModel(ServerFolder.Qwen);
        _folder.InstallAdapter(ServerFolder.Qwen, 1_000_000_000);
        _picture = File.ReadAllBytes(_folder.WriteScene("scene.png", 64, 48, new SKRectI(16, 16, 32, 32)));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Ask_UrgentlyDuringAnEdit_IsDrawnFirstAndTheEditAfterIt()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        Guid edit = Guid.CreateVersion7();
        await client.Drawings.StartEditingAsync(edit, [_picture], Slow);
        await Eventually.TrueAsync(() => !engine.Begun.IsEmpty);

        await server.Client(HostedServer.KeynexKey).Drawings.StartAsync(Guid.CreateVersion7(), Urgent("cut"));
        await Eventually.TrueAsync(() => engine.Begun.Count == 2);
        DrawingReport waiting = (await client.Drawings.FindAsync(edit))!;
        engine.LetGo(2);
        await DoneAsync(server, 2);

        Assert.Equal((DrawingState.Waiting, 1), (waiting.State, waiting.QueuedAhead));
        Assert.Equal(["edit"], engine.Stopped);
        Assert.Equal(["edit", "cut", "edit"], engine.Begun);
        Assert.Equal(DrawingState.Drawn, (await client.Drawings.FindAsync(edit))!.State);
    }

    [Fact]
    public async Task Ask_UrgentlyDuringAnEnlargement_IsDrawnFirstAndTheEnlargementAfterIt()
    {
        HeldDrawingEngine drawer = new();
        HeldEnlargementEngine enlarger = new(isHolding: true);
        await using HostedServer server = new(_folder, drawer) { EnlargementEngine = enlarger };
        ImageryClient client = server.Client();
        await client.Enlargements.StartAsync(Guid.CreateVersion7(), _picture, new EnlargementRequest());
        await Eventually.TrueAsync(() => !enlarger.Begun.IsEmpty);

        DrawingReport urgent = await client.Drawings.DrawAsync(Urgent("cut"));
        await Eventually.TrueAsync(() => enlarger.Begun.Count == 2);
        enlarger.LetGo();
        await DoneAsync(server, 2);

        Assert.Equal(DrawingState.Drawn, urgent.State);
        Assert.Single(enlarger.Stopped);
    }

    /// <summary>A client that asks urgently again and again would otherwise keep the edit from ever being finished.</summary>
    [Fact]
    public async Task Ask_UrgentlyAgainAndAgain_LetsTheEditGoOnAfterItGaveWayTwice()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        await client.Drawings.StartEditingAsync(Guid.CreateVersion7(), [_picture], Slow);

        for (int times = 1; times <= WorkQueue.MaxGivingWay; times++)
        {
            await Eventually.TrueAsync(() => engine.Begun.Count(prompt => prompt == "edit") == times);
            await client.Drawings.StartAsync(Guid.CreateVersion7(), Urgent("cut"));
            await Eventually.TrueAsync(() => engine.Begun.Count(prompt => prompt == "cut") == times);
            engine.LetGo();
        }

        await Eventually.TrueAsync(() => engine.Begun.Count == 5);
        await client.Drawings.StartAsync(Guid.CreateVersion7(), Urgent("last"));
        engine.LetGo(2);
        await DoneAsync(server, 4);

        Assert.Equal(["edit", "edit"], engine.Stopped);
        Assert.Equal(["edit", "cut", "edit", "cut", "edit", "last"], engine.Begun);
    }

    [Theory]
    [InlineData(Urgency.High, Urgency.High)]
    [InlineData(Urgency.Low, Urgency.Normal)]
    public async Task Ask_NoMoreUrgentlyThanThat_WaitsForTheEndOfTheEdit(Urgency running, Urgency asked)
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        await client.Drawings.StartEditingAsync(Guid.CreateVersion7(), [_picture], Slow with { Urgency = running });
        await Eventually.TrueAsync(() => !engine.Begun.IsEmpty);

        await client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "other", Urgency = asked });
        engine.LetGo(2);
        await DoneAsync(server, 2);

        Assert.Empty(engine.Stopped);
        Assert.Equal(["edit", "other"], engine.Begun);
    }

    [Fact]
    public async Task Ask_UrgentlyDuringADrawingFromWords_WaitsTheSecondsItTakes()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        await client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "first" });
        await Eventually.TrueAsync(() => !engine.Begun.IsEmpty);

        await client.Drawings.StartAsync(Guid.CreateVersion7(), Urgent("cut"));
        engine.LetGo(2);
        await DoneAsync(server, 2);

        Assert.Empty(engine.Stopped);
    }

    /// <summary>The removal comes while the worker is still letting go of the edit: nothing of it may stay.</summary>
    [Fact]
    public async Task Remove_AnEditThatGivesWay_LeavesNothingOfIt()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        Guid edit = Guid.CreateVersion7();
        await client.Drawings.StartEditingAsync(edit, [_picture], Slow);
        await Eventually.TrueAsync(() => !engine.Begun.IsEmpty);

        Task urgent = client.Drawings.StartAsync(Guid.CreateVersion7(), Urgent("cut"));
        Task<bool> removal = client.Drawings.TryRemoveAsync(edit);
        await Task.WhenAll(urgent, removal);
        engine.LetGo();
        await DoneAsync(server, 1);

        Assert.True(await removal);
        Assert.Null(await client.Drawings.FindAsync(edit));
        Assert.Equal(["edit", "cut"], engine.Begun);
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "sources")));
    }

    private static DrawingRequest Urgent(string prompt) => new() { Prompt = prompt, Urgency = Urgency.High };

    private static Task DoneAsync(HostedServer server, int count) =>
        Eventually.TrueAsync(() => server.Part<WorkStore>().CountIn(WorkState.Done) == count);
}
