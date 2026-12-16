using Snail.Imagery.Server.Models;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Tests.Models;

/// <summary>Taking a model away: never from under somebody who was not asked.</summary>
public sealed class ModelRemovalTests : IDisposable
{
    private const string Usual = "flux2-klein-4b";

    private const string Other = "z-image-turbo";

    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task TryRemoveModel_NobodyElseUses_DeletesItsFiles()
    {
        _folder.InstallModel(ServerFolder.ZImage);
        HeldWeights weights = new(_folder);
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = weights };
        ImageryClient client = server.Client();
        await client.DrawAsync(new DrawingRequest { Prompt = "a lemon", Model = Other });

        bool isRemoved = await client.TryRemoveModelAsync(Other);

        Assert.True(isRemoved);
        Assert.Equal([Other], weights.Deleted);
        Assert.False((await client.FindModelAsync(Other))!.IsInstalled);
    }

    [Fact]
    public async Task TryRemoveModel_ThatIsNotThere_IsFalse()
    {
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = new HeldWeights(_folder) };

        Assert.False(await server.Client().TryRemoveModelAsync(Other));
        Assert.False(await server.Client().TryRemoveModelAsync("sdxl"));
    }

    /// <summary>Cookbook runs the same files past the server: deleted from here, they are gone from under it.</summary>
    [Fact]
    public async Task TryRemoveModel_OthersUse_IsRefusedWithTheirNames()
    {
        HeldWeights weights = new(_folder);
        await using HostedServer server = new(_folder, new HeldEngine(), ("Imagery:Neighbours:0:Name", "Cookbook"), ("Imagery:Neighbours:0:Models:0", Usual)) { Weights = weights };
        await server.Client(HostedServer.KeynexKey).DrawAsync(new DrawingRequest { Prompt = "a car" });

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().TryRemoveModelAsync(Usual));

        Assert.Equal(RefusalTypes.InUse, refused.Refusal.Type);
        Assert.All(["Cookbook", "keynex", "names no model"], user => Assert.Contains(user, refused.Refusal.Error, StringComparison.Ordinal));
        Assert.Empty(weights.Deleted);
        Assert.True((await server.Client().FindModelAsync(Usual))!.IsInstalled);
    }

    [Fact]
    public async Task TryRemoveModel_OthersUse_IsDoneWhenInsisted()
    {
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = new HeldWeights(_folder) };
        ImageryClient client = server.Client();

        Assert.True(await client.TryRemoveModelAsync(Usual, evenIfUsed: true));
        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => client.DrawAsync(new DrawingRequest { Prompt = "a lemon" }));

        Assert.Equal(RefusalTypes.NotInstalled, refused.Refusal.Type);
    }

    [Fact]
    public async Task TryRemoveModel_WithAnUnfinishedDrawing_IsRefusedEvenWhenInsisted()
    {
        HeldEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine) { Weights = new HeldWeights(_folder) };
        ImageryClient client = server.Client();
        await client.StartDrawingAsync(Guid.NewGuid(), new DrawingRequest { Prompt = "a lemon" });

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => client.TryRemoveModelAsync(Usual, evenIfUsed: true));
        engine.LetGo();

        Assert.Equal(RefusalTypes.InUse, refused.Refusal.Type);
        Assert.True((await client.FindModelAsync(Usual))!.IsInstalled);
    }

    /// <summary>A drawing accepted while the files go would be drawn with half a model.</summary>
    [Fact]
    public async Task Model_WhileItIsRemoved_IsNeitherDrawnWithNorInstalled()
    {
        HeldWeights weights = new(_folder) { IsHoldingRemovals = true };
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = weights };
        ImageryClient client = server.Client();
        ModelShelf shelf = server.Part<ModelShelf>();

        Task<bool> removal = client.TryRemoveModelAsync(Usual, evenIfUsed: true);
        await Eventually.TrueAsync(() => shelf.IsWithdrawn(ServerFolder.Flux));
        ImageryException drawing = await Assert.ThrowsAsync<ImageryException>(() => client.StartDrawingAsync(Guid.NewGuid(), new DrawingRequest { Prompt = "a lemon" }));
        ImageryException install = await Assert.ThrowsAsync<ImageryException>(() => client.StartInstallingModelAsync(Usual));
        weights.LetRemovalGo();

        Assert.True(await removal);
        Assert.Equal((RefusalTypes.NotInstalled, RefusalTypes.Conflict), (drawing.Refusal.Type, install.Refusal.Type));
        Assert.True((await client.InstallModelAsync(Usual)).IsInstalled);
    }

    [Fact]
    public async Task TryRemoveModel_OnItsWay_StopsTheDownload()
    {
        HeldWeights weights = new(_folder, isHolding: true);
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = weights };
        ImageryClient client = server.Client();
        Task<ImageryModel> installing = client.InstallModelAsync(Other);
        await Eventually.TrueAsync(() => !weights.Begun.IsEmpty);

        Assert.True(await client.TryRemoveModelAsync(Other));
        ImageryException stopped = await Assert.ThrowsAsync<ImageryException>(() => installing);

        Assert.Equal(RefusalTypes.NotFound, stopped.Refusal.Type);
        Assert.Equal([Other], weights.Stopped);
        Assert.Null((await client.FindModelAsync(Other))!.Installation);
    }
}
