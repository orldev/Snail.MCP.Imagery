using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Tests.Chaos;

/// <summary>Many callers of the queue at one moment.</summary>
public sealed class QueueChaosTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>Tries to have one work done twice by asking for it from 64 threads.</summary>
    [Fact]
    public async Task Ask_TheSameIdFromManyThreads_DrawsOnce()
    {
        HeldDrawingEngine engine = new();
        using HostedServer server = new(_folder, engine);
        IImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();

        await Task.WhenAll(Enumerable.Range(0, 64).Select(_ => client.Drawings.StartAsync(id, new DrawingRequest { Prompt = "a lemon", Seeds = [7] })));
        await Eventually.TrueAsync(async () => (await client.Drawings.FindAsync(id))!.State == DrawingState.Drawn);

        Assert.Single(engine.Begun);
    }

    /// <summary>Tries to leave files behind, or to stop the queue, by removing half of the works at whatever moment they are in.</summary>
    [Fact]
    public async Task Remove_HalfOfTheWorksWhileTheyAreDrawn_DrawsTheRestAndLeavesNoFiles()
    {
        using HostedServer server = new(_folder, new HeldDrawingEngine(), ("Imagery:MaxUnfinished", "1000"));
        IImageryClient client = server.Client();
        Guid[] ids = [.. Enumerable.Range(0, 120).Select(_ => Guid.CreateVersion7())];

        await Parallel.ForEachAsync(ids.Index(), async (work, token) =>
        {
            await client.Drawings.StartAsync(work.Item, new DrawingRequest { Prompt = $"{work.Index}", Width = 256, Height = 256 }, token);

            if (work.Index % 2 == 0)
                Assert.True(await client.Drawings.TryRemoveAsync(work.Item, token));
        });
        Guid[] kept = [.. ids.Where((_, index) => index % 2 == 1)];
        await Eventually.TrueAsync(async () => (await Task.WhenAll(kept.Select(id => client.Drawings.FindAsync(id)))).All(drawing => drawing!.State == DrawingState.Drawn));
        await Eventually.TrueAsync(() => Directory.GetDirectories(Path.Combine(_folder.Data, "pictures")).Length == kept.Length);

        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "sources")));
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "arrivals")));
    }
}
