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

    /// <summary>Breaks the line wherever its worker and its sweeper touch the store: each of them stopped the whole server.</summary>
    [Theory]
    [InlineData(nameof(ILineStore.TakeNext))]
    [InlineData(nameof(ILineStore.Finish))]
    [InlineData(nameof(ILineStore.CountInterrupted))]
    [InlineData(nameof(ILineStore.Expired))]
    [InlineData(nameof(IModelBook.RecordUse))]
    public async Task Line_WhenTheDiskIsFullForAMoment_DrawsWithoutARestart(string sick)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Store = store => new SickStore(store, sick) };

        DrawingReport drawn = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });
        await Eventually.TrueAsync(() => server.Part<SickStore>().IsWell);

        Assert.Equal(DrawingState.Drawn, drawn.State);
        Assert.False(server.Part<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested);
    }

    /// <summary>Breaks the installer, which shares the process with the line.</summary>
    [Theory]
    [InlineData(nameof(IModelBook.Installations))]
    [InlineData(nameof(IModelBook.RemoveInstallation))]
    public async Task Installer_WhenTheDiskIsFullForAMoment_InstallsWithoutARestart(string sick)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine())
        {
            Store = store => new SickStore(store, sick),
            Weights = new HeldWeights(_folder)
        };
        ImageryClient client = server.Client();
        await Eventually.TrueAsync(() => sick != nameof(IModelBook.Installations) || server.Part<SickStore>().IsWell);

        ImageryModel installed = await client.Models.InstallAsync(Wanted);

        Assert.True(installed.IsInstalled);
        Assert.False(server.Part<IHostApplicationLifetime>().ApplicationStopping.IsCancellationRequested);
    }

    /// <summary>Breaks a removal once the model is off the shelf: it could be neither used, installed nor removed until a restart.</summary>
    [Fact]
    public async Task TryRemoveModel_WhenTheBookFails_LeavesTheModelToBeUsedAndRemoved()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine())
        {
            Store = store => new SickStore(store, nameof(IModelBook.RemoveInstallation)),
            Weights = new HeldWeights(_folder)
        };
        ImageryClient client = server.Client();

        await Assert.ThrowsAsync<ImageryException>(() => client.Models.TryRemoveAsync(ServerFolder.Flux.Name, evenIfUsed: true));

        Assert.True((await client.Models.FindAsync(ServerFolder.Flux.Name))!.IsInstalled);
        Assert.True(await client.Models.TryRemoveAsync(ServerFolder.Flux.Name, evenIfUsed: true));
    }
}
