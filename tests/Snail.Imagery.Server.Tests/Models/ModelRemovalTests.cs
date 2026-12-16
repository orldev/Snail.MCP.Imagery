using Snail.Imagery.Server.Adapters.HuggingFace;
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
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = weights };
        ImageryClient client = server.Client();
        await client.Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon", Model = Other });

        bool isRemoved = await client.Models.TryRemoveAsync(Other);

        Assert.True(isRemoved);
        Assert.Equal([Other], weights.Deleted);
        Assert.False((await client.Models.FindAsync(Other))!.IsInstalled);
    }

    [Fact]
    public async Task TryRemoveModel_ThatIsNotThere_IsFalse()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = new HeldWeights(_folder) };

        Assert.False(await server.Client().Models.TryRemoveAsync(Other));
        Assert.False(await server.Client().Models.TryRemoveAsync("sdxl"));
    }

    /// <summary>Cookbook runs the same files past the server: deleted from here, they are gone from under it.</summary>
    [Fact]
    public async Task TryRemoveModel_OthersUse_IsRefusedWithTheirNames()
    {
        HeldWeights weights = new(_folder);
        await using HostedServer server = new(_folder, new HeldDrawingEngine(), ("Imagery:Neighbours:0:Name", "Cookbook"), ("Imagery:Neighbours:0:Models:0", Usual)) { Weights = weights };
        await server.Client(HostedServer.KeynexKey).Drawings.DrawAsync(new DrawingRequest { Prompt = "a car" });

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().Models.TryRemoveAsync(Usual));

        Assert.Equal(RefusalTypes.InUse, refused.Refusal.Type);
        Assert.All(["Cookbook", "keynex", "names no model"], user => Assert.Contains(user, refused.Refusal.Error, StringComparison.Ordinal));
        Assert.Empty(weights.Deleted);
        Assert.True((await server.Client().Models.FindAsync(Usual))!.IsInstalled);
    }

    [Fact]
    public async Task TryRemoveModel_OthersUse_IsDoneWhenInsisted()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = new HeldWeights(_folder) };
        ImageryClient client = server.Client();

        Assert.True(await client.Models.TryRemoveAsync(Usual, evenIfUsed: true));
        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => client.Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" }));

        Assert.Equal(RefusalTypes.NotInstalled, refused.Refusal.Type);
    }

    [Fact]
    public async Task TryRemoveModel_WithAnUnfinishedDrawing_IsRefusedEvenWhenInsisted()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine) { Weights = new HeldWeights(_folder) };
        ImageryClient client = server.Client();
        await client.Drawings.StartAsync(Guid.NewGuid(), new DrawingRequest { Prompt = "a lemon" });

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => client.Models.TryRemoveAsync(Usual, evenIfUsed: true));
        engine.LetGo();

        Assert.Equal(RefusalTypes.InUse, refused.Refusal.Type);
        Assert.True((await client.Models.FindAsync(Usual))!.IsInstalled);
    }

    /// <summary>A drawing accepted while the files go would be drawn with half a model.</summary>
    [Fact]
    public async Task Model_WhileItIsRemoved_IsNeitherDrawnWithNorInstalled()
    {
        HeldWeights weights = new(_folder) { IsHoldingRemovals = true };
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = weights };
        ImageryClient client = server.Client();
        ModelStorage storage = server.Part<ModelStorage>();

        Task<bool> removal = client.Models.TryRemoveAsync(Usual, evenIfUsed: true);
        await Eventually.TrueAsync(() => storage.IsWithdrawn(ServerFolder.Flux));
        ImageryException drawing = await Assert.ThrowsAsync<ImageryException>(() => client.Drawings.StartAsync(Guid.NewGuid(), new DrawingRequest { Prompt = "a lemon" }));
        ImageryException install = await Assert.ThrowsAsync<ImageryException>(() => client.Models.StartInstallingAsync(Usual));
        weights.LetRemovalGo();

        Assert.True(await removal);
        Assert.Equal((RefusalTypes.NotInstalled, RefusalTypes.Conflict), (drawing.Refusal.Type, install.Refusal.Type));
        Assert.True((await client.Models.InstallAsync(Usual)).IsInstalled);
    }

    [Fact]
    public async Task TryRemoveModel_OnItsWay_StopsTheDownload()
    {
        HeldWeights weights = new(_folder, isHolding: true);
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = weights };
        ImageryClient client = server.Client();
        Task<ImageryModel> installing = client.Models.InstallAsync(Other);
        await Eventually.TrueAsync(() => !weights.Begun.IsEmpty);

        Assert.True(await client.Models.TryRemoveAsync(Other));
        ImageryException stopped = await Assert.ThrowsAsync<ImageryException>(() => installing);

        Assert.Equal(RefusalTypes.NotFound, stopped.Refusal.Type);
        Assert.Equal([Other], weights.Stopped);
        Assert.Null((await client.Models.FindAsync(Other))!.Installation);
    }
}
