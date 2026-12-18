using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Tests.Drawings;

/// <summary>A drawing from the asking to the removal, through the library every client uses.</summary>
public sealed class DrawingFlowTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(20);

    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Draw_WithTwoSeeds_GivesTwoPicturesInTheirOrder()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        ImageryClient client = server.Client();

        DrawingReport report = await client.Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon", Width = 640, Height = 256, Seeds = [9, 3] });

        Assert.Equal(DrawingState.Drawn, report.State);
        Assert.Equal([(1, 9), (2, 3)], report.Pictures.Select(picture => (picture.Number, picture.Seed)));
        Assert.All(report.Pictures, picture => Assert.Equal((640, 256), (picture.Width, picture.Height)));
    }

    [Fact]
    public async Task Draw_OfAnything_ReportsTheRevisionAndTheEngineThatDrewIt()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        DrawingReport report = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });

        Assert.Equal((ServerFolder.Flux.Revision, "held 1.0"), (report.Revision, report.Engine));
    }

    [Fact]
    public async Task Draw_OfAnything_ReportsWhenItIsDeleted()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        DrawingReport report = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });

        Assert.NotNull(report.ExpiresAt);
    }

    [Fact]
    public async Task ReadPicture_Drawn_GivesThePngItReported()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        DrawingReport report = await DrawWideAsync(server);

        byte[] original = (await server.Client().Drawings.ReadPictureAsync(report.Id, 1))!;

        Assert.Equal(report.Pictures[0].Bytes, original.Length);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], original[..4]);
    }

    [Fact]
    public async Task ReadPicture_PreviewOfADrawing_IsAJpegOfHalfItsSides()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        DrawingReport report = await DrawWideAsync(server);

        byte[] preview = (await server.Client().Drawings.ReadPictureAsync(report.Id, 1, PictureVariant.Preview))!;
        using SkiaSharp.SKBitmap small = SkiaSharp.SKBitmap.Decode(preview);

        Assert.Equal([0xFF, 0xD8], preview[..2]);
        Assert.Equal((512, 256), (small.Width, small.Height));
    }

    [Fact]
    public async Task ReadPicture_OfANumberTheDrawingHasNot_IsNone()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        DrawingReport report = await DrawWideAsync(server);

        Assert.Null(await server.Client().Drawings.ReadPictureAsync(report.Id, 2));
    }

    private static Task<DrawingReport> DrawWideAsync(HostedServer server) =>
        server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon", Width = 1024, Height = 512 });

    [Fact]
    public async Task Draw_WithNoSeed_ReportsTheOneTheServerPicked()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        DrawingReport report = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });

        Assert.True(Assert.Single(report.Pictures).Seed >= 0);
        Assert.Equal(4, report.Steps);
    }

    [Fact]
    public async Task StartDrawing_SentTwice_DrawsOnce()
    {
        HeldDrawingEngine engine = new();
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();

        await client.Drawings.StartAsync(id, new DrawingRequest { Prompt = "a lemon", Seeds = [1] });
        await FinishedAsync(client, id);
        DrawingReport again = await client.Drawings.StartAsync(id, new DrawingRequest { Prompt = "a lemon", Seeds = [1] });

        Assert.Equal(DrawingState.Drawn, again.State);
        Assert.Single(engine.Begun);
    }

    [Fact]
    public async Task StartDrawing_AnotherRequestUnderTheSameId_IsAConflict()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        Guid id = Guid.CreateVersion7();
        await server.Client().Drawings.StartAsync(id, new DrawingRequest { Prompt = "a lemon" });

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().Drawings.StartAsync(id, new DrawingRequest { Prompt = "a pear" }));

        Assert.Equal((HttpStatusCode.Conflict, ErrorTypes.Conflict), (refused.StatusCode, refused.Error.Type));
    }

    /// <summary>Two askings at the same moment are the lost answer and its retry: one drawing, not two.</summary>
    [Fact]
    public async Task StartDrawing_SentAtOnceManyTimes_DrawsOnce()
    {
        HeldDrawingEngine engine = new();
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();

        await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => client.Drawings.StartAsync(id, new DrawingRequest { Prompt = "a lemon" })));
        await FinishedAsync(client, id);

        Assert.Single(engine.Begun);
    }

    [Fact]
    public async Task Line_WithAnUrgentDrawing_DrawsItBeforeTheOthers()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();

        await client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "first" });
        await Eventually.TrueAsync(() => engine.Begun.Count == 1);
        Guid low = Guid.CreateVersion7();
        await client.Drawings.StartAsync(low, new DrawingRequest { Prompt = "low", Urgency = Urgency.Low });
        await client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "normal" });
        DrawingReport urgent = await client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "urgent", Urgency = Urgency.High });

        Assert.Equal(1, urgent.QueuedAhead);
        Assert.Equal(3, (await client.Drawings.FindAsync(low))!.QueuedAhead);
        ImageryStatus status = await client.GetStatusAsync();
        Assert.Equal((true, 3, "folio"), (status.IsBusy, status.Waiting, status.Client));

        engine.LetGo(4);
        await FinishedAsync(client, low);

        Assert.Equal(["first", "urgent", "normal", "low"], engine.Begun);
    }

    [Fact]
    public async Task FindDrawing_WithAWait_AnswersWhenTheStateChanges()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();
        await client.Drawings.StartAsync(id, new DrawingRequest { Prompt = "a lemon" });
        await Eventually.TrueAsync(() => !engine.Begun.IsEmpty);

        DrawingReport? early = await client.Drawings.FindAsync(id, TimeSpan.FromMilliseconds(50));
        Task<DrawingReport?> held = client.Drawings.FindAsync(id, Wait);
        engine.LetGo();

        Assert.Equal(DrawingState.Drawing, early!.State);
        Assert.Equal(DrawingState.Drawn, (await held)!.State);
    }

    [Fact]
    public async Task Remove_WhileItIsDrawn_StopsTheEngineAndDropsIt()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();
        await client.Drawings.StartAsync(id, new DrawingRequest { Prompt = "a lemon" });
        await Eventually.TrueAsync(() => !engine.Begun.IsEmpty);

        Assert.True(await client.Drawings.TryRemoveAsync(id));
        await Eventually.TrueAsync(() => !engine.Stopped.IsEmpty);

        Assert.Null(await client.Drawings.FindAsync(id));
        Assert.False(await client.Drawings.TryRemoveAsync(id));
        await Eventually.TrueAsync(() => Directory.GetDirectories(Path.Combine(_folder.Data, "pictures")).Length == 0);
    }

    /// <summary>The end of a removed drawing was written over the new one asked for under its id.</summary>
    [Fact]
    public async Task Remove_AndAskAgainUnderTheSameId_DrawsTheNewOne()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();
        await client.Drawings.StartAsync(id, new DrawingRequest { Prompt = "a lemon" });
        await Eventually.TrueAsync(() => !engine.Begun.IsEmpty);

        await client.Drawings.TryRemoveAsync(id);
        await client.Drawings.StartAsync(id, new DrawingRequest { Prompt = "a pear" });
        engine.LetGo();

        Assert.Equal(DrawingState.Drawn, (await FinishedAsync(client, id)).State);
        Assert.Equal(["a lemon", "a pear"], engine.Begun);
    }

    [Fact]
    public async Task Remove_Drawn_DeletesItsPictures()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        ImageryClient client = server.Client();
        DrawingReport report = await client.Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });

        Assert.True(await client.Drawings.TryRemoveAsync(report.Id));

        Assert.Null(await client.Drawings.ReadPictureAsync(report.Id, 1));
        Assert.Empty(Directory.GetDirectories(Path.Combine(_folder.Data, "pictures")));
    }

    [Fact]
    public async Task Draw_WhenTheEngineFails_SaysWhyAndGoesOnWithTheLine()
    {
        HeldDrawingEngine engine = new() { Instead = task => task.Prompt == "bad" ? new DrawingResult([], new ImageryError("no memory", null, ErrorTypes.Engine)) : null! };
        await using HostedServer server = new(_folder, engine);

        DrawingReport bad = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "bad" });
        DrawingReport good = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "good" });

        Assert.Equal((DrawingState.Failed, "no memory"), (bad.State, bad.Failure!.Message));
        Assert.Equal(DrawingState.Drawn, good.State);
    }

    [Fact]
    public async Task Draw_WhenTheEngineThrows_FailsItAndGoesOnWithTheLine()
    {
        HeldDrawingEngine engine = new() { Instead = task => task.Prompt == "bad" ? throw new InvalidOperationException("secret detail") : null! };
        await using HostedServer server = new(_folder, engine);

        DrawingReport bad = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "bad" });
        DrawingReport good = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "good" });

        Assert.Equal(ErrorTypes.Internal, bad.Failure!.Type);
        Assert.DoesNotContain("secret", bad.Failure.Message, StringComparison.Ordinal);
        Assert.Equal(DrawingState.Drawn, good.State);
    }

    [Fact]
    public async Task Draw_WhenAPictureIsMissing_IsAFailureOfTheEngine()
    {
        HeldDrawingEngine engine = new() { Instead = task => new DrawingResult([.. task.Seeds.Select(_ => "/nowhere.png")]) };
        await using HostedServer server = new(_folder, engine);

        DrawingReport report = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });

        Assert.Equal(ErrorTypes.Engine, report.Failure!.Type);
        Assert.Empty(report.Pictures);
    }

    [Fact]
    public async Task Draw_LongerThanTheLimit_IsStopped()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine, ("Imagery:WorkTimeout", "00:00:00.2"));

        DrawingReport report = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });

        Assert.Equal(ErrorTypes.Timeout, report.Failure!.Type);
        Assert.Single(engine.Stopped);
    }

    [Fact]
    public async Task StartDrawing_PastMaxUnfinished_IsRefused()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine(isHolding: true), ("Imagery:MaxUnfinished", "2"));
        ImageryClient client = server.Client();
        await client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "1" });
        await client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "2" });

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "3" }));
        DrawingReport other = await server.Client(HostedServer.KeynexKey).Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "3" });

        Assert.Equal(ErrorTypes.TooMany, refused.Error.Type);
        Assert.Equal(DrawingState.Waiting, other.State);
    }

    /// <summary>A stop of the server gives the drawing back to the queue, and the next start draws it.</summary>
    [Fact]
    public async Task Restart_InTheMiddleOfADrawing_DrawsItAgain()
    {
        Guid id = Guid.CreateVersion7();
        HeldDrawingEngine stopped = new(isHolding: true);

        await using (HostedServer first = new(_folder, stopped))
        {
            await first.Client().Drawings.StartAsync(id, new DrawingRequest { Prompt = "a lemon", Seeds = [5] });
            await Eventually.TrueAsync(() => !stopped.Begun.IsEmpty);
        }

        await using HostedServer second = new(_folder, new HeldDrawingEngine());
        DrawingReport report = await FinishedAsync(second.Client(), id);

        Assert.Single(stopped.Stopped);
        Assert.Equal(5, Assert.Single(report.Pictures).Seed);
    }

    /// <summary>A server that died told nobody: its drawing is still marked as being drawn when the next one starts.</summary>
    [Fact]
    public async Task Recover_AfterTheServerDiedTooManyTimes_GivesTheDrawingUp()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine(isHolding: true));
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();
        await client.Drawings.StartAsync(id, new DrawingRequest { Prompt = "a lemon" });
        WorkQueue queue = server.Part<WorkQueue>();
        WorkStore store = server.Part<WorkStore>();

        for (int death = 1; death < WorkQueue.MaxInterruptions; death++)
        {
            await Eventually.TrueAsync(() => store.CountIn(WorkState.Running) == 1);
            queue.Recover();
            Assert.Equal(DrawingState.Waiting, (await client.Drawings.FindAsync(id))!.State);
            store.TakeNext(DateTimeOffset.UtcNow);
        }

        queue.Recover();

        Assert.Equal(ErrorTypes.Interrupted, (await client.Drawings.FindAsync(id))!.Failure!.Type);
    }

    [Fact]
    public async Task RemoveExpired_PastTheKeepingTime_ForgetsTheDrawingAndItsPictures()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine(), ("Imagery:KeptFor", "00:00:00.001"));
        DrawingReport report = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });
        string stray = Directory.CreateDirectory(Path.Combine(_folder.Data, "pictures", Guid.NewGuid().ToString("D"))).FullName;
        await Task.Delay(20);

        server.Part<WorkQueue>().RemoveExpired();

        Assert.Null(await server.Client().Drawings.FindAsync(report.Id));
        Assert.False(Directory.Exists(stray));
        Assert.Empty(Directory.GetDirectories(Path.Combine(_folder.Data, "pictures")));
    }

    private static async Task<DrawingReport> FinishedAsync(ImageryClient client, Guid id)
    {
        using CancellationTokenSource limit = new(Wait);
        DrawingReport? report = await client.Drawings.FindAsync(id, cancellationToken: limit.Token);

        while (report is { State: DrawingState.Waiting or DrawingState.Drawing })
            report = await client.Drawings.FindAsync(id, TimeSpan.FromSeconds(5), limit.Token);

        return report ?? throw new InvalidOperationException("The drawing is gone.");
    }
}
