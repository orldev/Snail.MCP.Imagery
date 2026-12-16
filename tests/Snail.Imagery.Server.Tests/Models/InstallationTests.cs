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
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = new HeldWeights(_folder) };
        ImageryClient client = server.Client();

        ImageryModel model = await client.InstallModelAsync(Wanted);
        DrawingReport drawn = await client.DrawAsync(new DrawingRequest { Prompt = "a lemon", Model = Wanted });

        Assert.True(model is { IsInstalled: true, Installation: null });
        Assert.Equal((DrawingState.Drawn, 9, ServerFolder.ZImage.Revision), (drawn.State, drawn.Steps, drawn.Revision));
    }

    [Fact]
    public async Task StartInstallingModel_Twice_DownloadsOnce()
    {
        HeldWeights weights = new(_folder, isHolding: true);
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = weights };
        ImageryClient client = server.Client();

        ImageryModel first = await client.StartInstallingModelAsync(Wanted);
        ImageryModel second = await client.StartInstallingModelAsync(Wanted);
        weights.LetGo();
        ImageryModel installed = await client.InstallModelAsync(Wanted);

        Assert.Equal(first.Installation!.AskedAt, second.Installation!.AskedAt);
        Assert.True(installed.IsInstalled);
        Assert.Single(weights.Begun);
    }

    [Fact]
    public async Task FindModel_WhileItIsDownloaded_SaysHowMuchIsThere()
    {
        HeldWeights weights = new(_folder, isHolding: true);
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = weights };
        ImageryClient client = server.Client();
        await client.StartInstallingModelAsync(Wanted);
        await Eventually.TrueAsync(() => !weights.Begun.IsEmpty);

        WriteIncomplete(500);

        Assert.Equal(500, (await client.FindModelAsync(Wanted))!.Installation!.DoneBytes);
    }

    [Fact]
    public async Task InstallModel_WhenItFails_SaysWhyAndCanBeAskedAgain()
    {
        HeldWeights weights = new(_folder) { Failure = new ImageryRefusal("no network", null, RefusalTypes.Engine) };
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = weights };
        ImageryClient client = server.Client();

        ImageryModel failed = await client.InstallModelAsync(Wanted);
        weights.Failure = null;
        ImageryModel installed = await client.InstallModelAsync(Wanted);

        Assert.Equal("no network", failed.Installation!.Failure!.Error);
        Assert.True(installed.IsInstalled);
    }

    /// <summary>A program that ends well and brings less than the model is has not installed it.</summary>
    [Fact]
    public async Task InstallModel_ThatArrivesInPart_Fails()
    {
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = new HeldWeights(_folder) { Bytes = 10 } };

        ImageryModel model = await server.Client().InstallModelAsync(Wanted);

        Assert.False(model.IsInstalled);
        Assert.Contains("bytes are missing", model.Installation!.Failure!.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartInstallingModel_AcrossARestart_GoesOn()
    {
        HeldWeights first = new(_folder, isHolding: true);

        await using (HostedServer server = new(_folder, new HeldEngine()) { Weights = first })
        {
            await server.Client().StartInstallingModelAsync(Wanted);
            await Eventually.TrueAsync(() => !first.Begun.IsEmpty);
            WriteIncomplete(500);
        }

        await using HostedServer restarted = new(_folder, new HeldEngine()) { Weights = new HeldWeights(_folder) };
        ImageryModel? model = await restarted.Client().FindModelAsync(Wanted, TimeSpan.FromSeconds(20));

        Assert.True(model!.IsInstalled);
        Assert.Single(Directory.GetFiles(Path.Combine(_folder.FolderOf(ServerFolder.ZImage), "blobs")));
    }

    [Fact]
    public async Task StartInstallingModel_WithNoRoomOnTheDisk_IsRefused()
    {
        await using HostedServer server = new(_folder, new HeldEngine(), ("Imagery:SpareBytes", $"{long.MaxValue}")) { Weights = new HeldWeights(_folder) };

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().StartInstallingModelAsync(Wanted));

        Assert.Equal((HttpStatusCode.InsufficientStorage, RefusalTypes.NoSpace), (refused.StatusCode, refused.Refusal.Type));
    }

    [Fact]
    public async Task StartInstallingModel_Unknown_IsRefused()
    {
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = new HeldWeights(_folder) };

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().StartInstallingModelAsync("sdxl"));

        Assert.Equal(RefusalTypes.NotFound, refused.Refusal.Type);
        Assert.Contains("flux2-klein-4b", refused.Refusal.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Models_WithAKeyThatMayOnlyDraw_AreReadAndNotManaged()
    {
        HeldWeights weights = new(_folder);
        await using HostedServer server = new(_folder, new HeldEngine()) { Weights = weights };
        ImageryClient keynex = server.Client(HostedServer.KeynexKey);

        ImageryException install = await Assert.ThrowsAsync<ImageryException>(() => keynex.StartInstallingModelAsync(Wanted));
        ImageryException removal = await Assert.ThrowsAsync<ImageryException>(() => keynex.TryRemoveModelAsync("flux2-klein-4b", evenIfUsed: true));

        Assert.Equal((RefusalTypes.Forbidden, RefusalTypes.Forbidden), (install.Refusal.Type, removal.Refusal.Type));
        Assert.True((await keynex.GetModelsAsync())[0].IsInstalled);
        Assert.Empty(weights.Begun);
    }

    private void WriteIncomplete(int bytes)
    {
        string blobs = Directory.CreateDirectory(Path.Combine(_folder.FolderOf(ServerFolder.ZImage), "blobs")).FullName;

        File.WriteAllBytes(Path.Combine(blobs, "aa.1.incomplete"), new byte[bytes]);
    }
}
