using System.Net;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Tests.Models;

/// <summary>Bringing a model in, the way a client lives through it.</summary>
public sealed class InstallationTests : IDisposable
{
    private const string Wanted = "z-image-turbo";

    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task InstallModel_UntilItIsThere_LetsItDraw()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = new HeldWeights(_folder) };
        ImageryClient client = server.Client();

        ImageryModel model = await client.Models.InstallAsync(Wanted);
        DrawingReport drawn = await client.Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon", Model = Wanted });

        Assert.True(model is { IsInstalled: true, Installation: null });
        Assert.Equal((DrawingState.Drawn, 9, ServerFolder.ZImage.Revision), (drawn.State, drawn.Steps, drawn.Revision));
    }

    [Fact]
    public async Task StartInstallingModel_Twice_DownloadsOnce()
    {
        HeldWeights weights = new(_folder, isHolding: true);
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = weights };
        ImageryClient client = server.Client();

        ImageryModel first = await client.Models.StartInstallingAsync(Wanted);
        ImageryModel second = await client.Models.StartInstallingAsync(Wanted);
        weights.LetGo();
        ImageryModel installed = await client.Models.InstallAsync(Wanted);

        Assert.Equal(first.Installation!.CreatedAt, second.Installation!.CreatedAt);
        Assert.True(installed.IsInstalled);
        Assert.Single(weights.Begun);
    }

    [Fact]
    public async Task FindModel_WhileItIsDownloaded_SaysHowMuchIsThere()
    {
        HeldWeights weights = new(_folder, isHolding: true);
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = weights };
        ImageryClient client = server.Client();
        await client.Models.StartInstallingAsync(Wanted);
        await Eventually.TrueAsync(() => !weights.Begun.IsEmpty);

        WriteIncomplete(500);

        Assert.Equal(500, (await client.Models.FindAsync(Wanted))!.Installation!.DoneBytes);
    }

    [Fact]
    public async Task InstallModel_WhenItFails_SaysWhyAndCanBeAskedAgain()
    {
        HeldWeights weights = new(_folder) { Failure = new ImageryError("no network", null, ErrorTypes.Engine) };
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = weights };
        ImageryClient client = server.Client();

        ImageryModel failed = await client.Models.InstallAsync(Wanted);
        weights.Failure = null;
        ImageryModel installed = await client.Models.InstallAsync(Wanted);

        Assert.Equal("no network", failed.Installation!.Failure!.Message);
        Assert.True(installed.IsInstalled);
    }

    /// <summary>A program that ends well and brings less than the model is has not installed it.</summary>
    [Fact]
    public async Task InstallModel_ThatArrivesInPart_Fails()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = new HeldWeights(_folder) { Bytes = 10 } };

        ImageryModel model = await server.Client().Models.InstallAsync(Wanted);

        Assert.False(model.IsInstalled);
        Assert.Contains("bytes are missing", model.Installation!.Failure!.Message, StringComparison.Ordinal);
    }

    /// <summary>A connection that goes silent held back every model asked for after it.</summary>
    [Fact]
    public async Task InstallModel_WhenNoByteComes_GivesUpAndLetsTheNextOneIn()
    {
        HeldWeights weights = new(_folder, isHolding: true);
        await using HostedServer server = new(_folder, new HeldDrawingEngine(), ("Imagery:StallTimeout", "00:01:00")) { Weights = weights, Time = new HurriedTime() };
        ImageryClient client = server.Client();

        ImageryModel silent = await client.Models.InstallAsync(Wanted);
        weights.LetGo();
        ImageryModel next = await client.Models.InstallAsync(ServerFolder.SeedVr.Name);

        Assert.Equal(ErrorTypes.Timeout, silent.Installation!.Failure!.Type);
        Assert.True(next.IsInstalled);
    }

    [Fact]
    public async Task StartInstallingModel_AcrossARestart_GoesOn()
    {
        HeldWeights first = new(_folder, isHolding: true);

        await using (HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = first })
        {
            await server.Client().Models.StartInstallingAsync(Wanted);
            await Eventually.TrueAsync(() => !first.Begun.IsEmpty);
            WriteIncomplete(500);
        }

        await using HostedServer restarted = new(_folder, new HeldDrawingEngine()) { Weights = new HeldWeights(_folder) };
        ImageryModel? model = await restarted.Client().Models.FindAsync(Wanted, TimeSpan.FromSeconds(20));

        Assert.True(model!.IsInstalled);
        Assert.Single(Directory.GetFiles(Path.Combine(_folder.FolderOf(ServerFolder.ZImage), "blobs")));
    }

    [Fact]
    public async Task StartInstallingModel_WithNoRoomOnTheDisk_IsRefused()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine(), ("Imagery:SpareBytes", $"{long.MaxValue}")) { Weights = new HeldWeights(_folder) };

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().Models.StartInstallingAsync(Wanted));

        Assert.Equal((HttpStatusCode.InsufficientStorage, ErrorTypes.NoSpace), (refused.StatusCode, refused.Error.Type));
    }

    /// <summary>
    /// Leaves room on the disk for either model alone but not for both, as the real disk stands: each was once let in
    /// against the same free bytes.
    /// </summary>
    [Fact]
    public async Task StartInstallingModel_WhileAnotherDownloadTakesTheRoom_IsRefused()
    {
        long spare = new DriveInfo(_folder.Models).AvailableFreeSpace - ServerFolder.Sam.Bytes - (ServerFolder.BiRefNet.Bytes / 2);
        HeldWeights weights = new(_folder, isHolding: true);
        await using HostedServer server = new(_folder, new HeldDrawingEngine(), ("Imagery:SpareBytes", $"{spare}")) { Weights = weights };
        ImageryClient client = server.Client();

        await client.Models.StartInstallingAsync(ServerFolder.Sam.Name);
        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => client.Models.StartInstallingAsync(ServerFolder.BiRefNet.Name));
        weights.LetGo();

        Assert.Equal(ErrorTypes.NoSpace, refused.Error.Type);
    }

    [Fact]
    public async Task StartInstallingModel_Unknown_IsRefused()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = new HeldWeights(_folder) };

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().Models.StartInstallingAsync("sdxl"));

        Assert.Equal(ErrorTypes.NotFound, refused.Error.Type);
        Assert.Contains("flux2-klein-4b", refused.Error.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Models_WithAKeyThatMayOnlyDraw_AreReadAndNotManaged()
    {
        HeldWeights weights = new(_folder);
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { Weights = weights };
        ImageryClient keynex = server.Client(HostedServer.KeynexKey);

        ImageryException install = await Assert.ThrowsAsync<ImageryException>(() => keynex.Models.StartInstallingAsync(Wanted));
        ImageryException removal = await Assert.ThrowsAsync<ImageryException>(() => keynex.Models.TryRemoveAsync("flux2-klein-4b", evenIfUsed: true));

        Assert.Equal((ErrorTypes.Forbidden, ErrorTypes.Forbidden), (install.Error.Type, removal.Error.Type));
        Assert.True((await keynex.Models.GetAllAsync())[0].IsInstalled);
        Assert.Empty(weights.Begun);
    }

    private void WriteIncomplete(int bytes)
    {
        string blobs = Directory.CreateDirectory(Path.Combine(_folder.FolderOf(ServerFolder.ZImage), "blobs")).FullName;

        File.WriteAllBytes(Path.Combine(blobs, "aa.1.incomplete"), new byte[bytes]);
    }
}
