using System.Net;
using SkiaSharp;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Domain.Enlargements;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Enlargements;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Tests.Enlargements;

/// <summary>An enlargement from the asking to the removal, through the library every client uses; the model itself is held.</summary>
public sealed class EnlargementFlowTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    private readonly byte[] _picture;

    public EnlargementFlowTests()
    {
        _folder.InstallModel(ServerFolder.SeedVr);
        _picture = File.ReadAllBytes(_folder.WriteScene("scene.png", 64, 48));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Enlarge_APicture_GivesALargerOneAndForgetsTheSmall()
    {
        HeldEnlargementEngine enlarger = new();
        await using HostedServer server = ServerWith(enlarger);
        ImageryClient client = server.Client();

        EnlargementReport report = await client.Enlargements.EnlargeAsync(_picture, new EnlargementRequest { Scale = 3 });
        byte[]? larger = await client.Enlargements.ReadPictureAsync(report.Id);
        using SKBitmap picture = SKBitmap.Decode(larger);

        Assert.Equal((EnlargementState.Enlarged, 192, 144, "held 1.0"), (report.State, report.Width, report.Height, report.Engine));
        Assert.Equal((ServerFolder.SeedVr.Name, ServerFolder.SeedVr.Revision), (report.Model, report.Revision));
        Assert.Equal((192, 144, 144), (picture.Width, picture.Height, enlarger.Begun.Single().ShortSide));
        Assert.NotNull(await client.Enlargements.ReadPictureAsync(report.Id, PictureVariant.Preview));
        Assert.Equal(["1.jpg", "1.png"], Directory.GetFiles(Path.Combine(_folder.Data, "pictures", report.Id.ToString("D"))).Select(Path.GetFileName).Order());
        Assert.Empty(FilesIn("sources"));
        Assert.Empty(FilesIn("arrivals"));
    }

    /// <summary>The model drops transparency and shows the colour under it, black as a rule.</summary>
    [Fact]
    public async Task Enlarge_APictureWithTransparency_ShowsItToTheModelOnWhite()
    {
        using SKBitmap clear = new(new SKImageInfo(40, 30, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        clear.Erase(SKColors.Transparent);
        using SKData data = clear.Encode(SKEncodedImageFormat.Png, 100);
        HeldEnlargementEngine enlarger = new();
        await using HostedServer server = ServerWith(enlarger);

        await server.Client().Enlargements.EnlargeAsync(data.ToArray());

        Assert.Equal((40, 30, SKColors.White), enlarger.Seen);
    }

    [Fact]
    public async Task StartEnlargement_SentTwice_IsDoneOnceAndTellsAnotherScaleApart()
    {
        HeldEnlargementEngine enlarger = new();
        await using HostedServer server = ServerWith(enlarger);
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();

        await client.Enlargements.StartAsync(id, _picture, new EnlargementRequest());
        await Eventually.TrueAsync(() => server.Part<WorkStore>().CountIn(WorkState.Done) == 1);
        EnlargementReport again = await client.Enlargements.StartAsync(id, _picture, new EnlargementRequest());
        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => client.Enlargements.StartAsync(id, _picture, new EnlargementRequest { Scale = 4 }));

        Assert.Equal(EnlargementState.Enlarged, again.State);
        Assert.Equal((HttpStatusCode.Conflict, ErrorTypes.Conflict), (refused.StatusCode, refused.Error.Type));
        Assert.Single(enlarger.Begun);
        Assert.Empty(FilesIn("arrivals"));
    }

    [Fact]
    public async Task Find_UnderTheAddressOfAnotherKindOrClient_KnowsNothing()
    {
        await using HostedServer server = ServerWith(new HeldEnlargementEngine());
        EnlargementReport report = await server.Client().Enlargements.EnlargeAsync(_picture);

        Assert.Null(await server.Client().Cutouts.FindAsync(report.Id));
        Assert.Null(await server.Client().Drawings.FindAsync(report.Id));
        Assert.Null(await server.Client(HostedServer.KeynexKey).Enlargements.FindAsync(report.Id));
        Assert.Null(await server.Client(HostedServer.KeynexKey).Enlargements.ReadPictureAsync(report.Id));
        Assert.Equal(EnlargementState.Enlarged, (await server.Client().Enlargements.FindAsync(report.Id))!.State);
    }

    [Fact]
    public async Task TryRemove_InTheMiddle_StopsTheModelAndDeletesThePicture()
    {
        HeldEnlargementEngine enlarger = new(isHolding: true);
        await using HostedServer server = ServerWith(enlarger);
        Guid id = Guid.CreateVersion7();
        await server.Client().Enlargements.StartAsync(id, _picture, new EnlargementRequest());
        await Eventually.TrueAsync(() => !enlarger.Begun.IsEmpty);

        Assert.Null(await server.Client().Enlargements.ReadPictureAsync(id));
        Assert.True(await server.Client().Enlargements.TryRemoveAsync(id));
        await Eventually.TrueAsync(() => !enlarger.Stopped.IsEmpty);
        await Eventually.TrueAsync(() => Directory.GetDirectories(Path.Combine(_folder.Data, "pictures")).Length == 0);

        Assert.Empty(FilesIn("sources"));
    }

    /// <summary>The picture waits on the disk with the queue, so a new start has something to make larger.</summary>
    [Fact]
    public async Task Restart_InTheMiddleOfAnEnlargement_DoesItAgain()
    {
        Guid id = Guid.CreateVersion7();
        HeldEnlargementEngine stopped = new(isHolding: true);

        await using (HostedServer first = ServerWith(stopped))
        {
            await first.Client().Enlargements.StartAsync(id, _picture, new EnlargementRequest { Scale = 4 });
            await Eventually.TrueAsync(() => !stopped.Begun.IsEmpty);
        }

        await using HostedServer second = ServerWith(new HeldEnlargementEngine());
        second.Client();
        await Eventually.TrueAsync(() => second.Part<WorkStore>().CountIn(WorkState.Done) == 1);
        EnlargementReport report = (await second.Client().Enlargements.FindAsync(id))!;

        Assert.Equal((EnlargementState.Enlarged, 256), (report.State, report.Width));
    }

    [Fact]
    public async Task Enlarge_WhenTheModelFails_AnswersWithTheReason()
    {
        HeldEnlargementEngine enlarger = new() { Instead = new EnlargementResult(null, new ImageryError("out of memory", null, ErrorTypes.Engine)) };
        await using HostedServer server = ServerWith(enlarger);

        EnlargementReport report = await server.Client().Enlargements.EnlargeAsync(_picture);

        Assert.Equal((EnlargementState.Failed, "out of memory"), (report.State, report.Failure!.Message));
        Assert.Null(await server.Client().Enlargements.ReadPictureAsync(report.Id));
        Assert.Empty(FilesIn("sources"));
    }

    [Fact]
    public async Task Enlarge_WhenTheModelWritesNothing_SaysSo()
    {
        HeldEnlargementEngine enlarger = new() { Instead = new EnlargementResult("/nowhere/larger.png") };
        await using HostedServer server = ServerWith(enlarger);

        EnlargementReport report = await server.Client().Enlargements.EnlargeAsync(_picture);

        Assert.Equal(ErrorTypes.Engine, report.Failure!.Type);
    }

    [Fact]
    public async Task Enlarge_WithTheUsualModel_RecordsThatItIsUsed()
    {
        await using HostedServer server = ServerWith(new HeldEnlargementEngine());

        await server.Client().Enlargements.EnlargeAsync(_picture);
        ImageryModel model = (await server.Client().Models.FindAsync(ServerFolder.SeedVr.Name))!;

        Assert.NotNull(model.LastUsedAt);
    }

    private HostedServer ServerWith(HeldEnlargementEngine enlarger) => new(_folder, new HeldDrawingEngine()) { EnlargementEngine = enlarger };

    private string[] FilesIn(string folder) => Directory.GetFiles(Path.Combine(_folder.Data, folder));
}
