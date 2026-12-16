using Microsoft.Extensions.Hosting;
using Snail.Imagery.Server.Application.Ports;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Tests.Chaos;

/// <summary>A full disk under the server: it loses a moment and never the server.</summary>
public sealed class StoreChaosTests : IDisposable
{
    private const string Wanted = "z-image-turbo";

    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>Breaks the queue wherever its worker and what clears away the expired touch the store: each of them stopped the whole server.</summary>
    [Theory]
    [InlineData(nameof(IWorkStore.TakeNext))]
    [InlineData(nameof(IWorkStore.Finish))]
    [InlineData(nameof(IWorkStore.CountInterrupted))]
    [InlineData(nameof(IWorkStore.Expired))]
    [InlineData(nameof(IModelUsageStore.RecordUse))]
    public async Task Line_WhenTheDiskIsFullForAMoment_DrawsWithoutARestart(string sick)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Store = store => new FailingStore(store, sick) };

        DrawingReport drawn = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });
        await Eventually.TrueAsync(() => server.Part<FailingStore>().IsWell);

        Assert.Equal(DrawingState.Drawn, drawn.State);
        Assert.False(server.Part<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested);
    }

    /// <summary>Breaks the installer, which shares the process with the queue.</summary>
    [Theory]
    [InlineData(nameof(IModelUsageStore.Installations))]
    [InlineData(nameof(IModelUsageStore.RemoveInstallation))]
    public async Task Installer_WhenTheDiskIsFullForAMoment_InstallsWithoutARestart(string sick)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine())
        {
            Store = store => new FailingStore(store, sick),
            Weights = new HeldWeights(_folder)
        };
        ImageryClient client = server.Client();
        await Eventually.TrueAsync(() => sick != nameof(IModelUsageStore.Installations) || server.Part<FailingStore>().IsWell);

        ImageryModel installed = await client.Models.InstallAsync(Wanted);

        Assert.True(installed.IsInstalled);
        Assert.False(server.Part<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested);
    }

    /// <summary>Breaks a removal once the model is withdrawn: it could be neither used, installed nor removed until a restart.</summary>
    [Fact]
    public async Task TryRemoveModel_WhenTheBookFails_LeavesTheModelToBeUsedAndRemoved()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine())
        {
            Store = store => new FailingStore(store, nameof(IModelUsageStore.RemoveInstallation)),
            Weights = new HeldWeights(_folder)
        };
        ImageryClient client = server.Client();

        await Assert.ThrowsAsync<ImageryException>(() => client.Models.TryRemoveAsync(ServerFolder.Flux.Name, evenIfUsed: true));

        Assert.True((await client.Models.FindAsync(ServerFolder.Flux.Name))!.IsInstalled);
        Assert.True(await client.Models.TryRemoveAsync(ServerFolder.Flux.Name, evenIfUsed: true));
    }
}
