using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using SkiaSharp;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Tests.Drawings;

/// <summary>A drawing that begins with photos, through the library every client uses.</summary>
public sealed class EditingFlowTests : IDisposable
{
    private static readonly DrawingRequest Request = new() { Prompt = "the car of the first photo on the road of the second", Seeds = [5] };

    private readonly ServerFolder _folder = new();

    public EditingFlowTests() => _folder.InstallModel(ServerFolder.Qwen);

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Edit_WithAPhoto_DrawsWithTheUsualModelInTheShapeOfThePhoto()
    {
        HeldDrawingEngine engine = new();
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();

        DrawingReport report = await client.Drawings.EditAsync([Photo(800, 600)], Request);

        Assert.Equal((DrawingState.Drawn, "qwen-image-edit-2511", 8), (report.State, report.Model, report.Steps));
        Assert.Equal((1, 5, 1184, 880), Assert.Single(report.Pictures) is var picture ? (picture.Number, picture.Seed, picture.Width, picture.Height) : default);
        Assert.NotNull(await client.Drawings.ReadPictureAsync(report.Id, 1));
    }

    [Fact]
    public async Task Edit_WhenItEnds_LeavesNoPhotoOnTheServer()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        DrawingReport report = await server.Client().Drawings.EditAsync([Photo(800, 600)], Request);

        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "sources")));
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "arrivals")));
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "pictures", report.Id.ToString("D")), "photo-*"));
    }

    /// <summary>mflux stretches a photo to the size of the picture, so one of another shape reaches it on a white sheet of that size.</summary>
    [Fact]
    public async Task Edit_WithPhotosOfTwoShapes_KeepsTheProportionsOfBoth()
    {
        HeldDrawingEngine engine = new();
        await using HostedServer server = new(_folder, engine);

        await server.Client().Drawings.EditAsync([Photo(801, 600), Photo(300, 900)], Request);

        Assert.Equal(2, engine.Photos.Count);
        Assert.All(engine.Photos, photo => Assert.Equal((1184, 880), (photo.Width, photo.Height)));
        Assert.All(engine.Photos, photo => Assert.InRange(photo.Middle.Red, 0, 30));
        Assert.InRange(engine.Photos[0].Corner.Red, 0, 30);
        Assert.Equal(SKColors.White, engine.Photos[1].Corner);
    }

    [Fact]
    public async Task StartEditing_SentTwice_DrawsOnceAndTellsOtherPhotosApart()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine);
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();
        byte[] first = Photo(800, 600);
        byte[] second = Photo(640, 480);

        await client.Drawings.StartEditingAsync(id, [first, second], Request);
        DrawingReport again = await client.Drawings.StartEditingAsync(id, [first, second], Request);

        Assert.Equal(id, again.Id);
        Assert.Equal(ErrorTypes.Conflict, (await RefusalOf(() => client.Drawings.StartEditingAsync(id, [second, first], Request))).Type);
        Assert.Equal(ErrorTypes.Conflict, (await RefusalOf(() => client.Drawings.StartEditingAsync(id, [first], Request))).Type);
        Assert.Equal(ErrorTypes.Conflict, (await RefusalOf(() => client.Drawings.StartAsync(id, Request))).Type);
        await Eventually.TrueAsync(() => engine.Begun.Count == 1);
    }

    /// <summary>The photos wait on the disk: a server that stops in the middle draws from them again.</summary>
    [Fact]
    public async Task Restart_InTheMiddle_DrawsFromThePhotosAgain()
    {
        Guid id = Guid.CreateVersion7();
        HeldDrawingEngine stopped = new(isHolding: true);

        await using (HostedServer first = new(_folder, stopped))
        {
            await first.Client().Drawings.StartEditingAsync(id, [Photo(800, 600), Photo(640, 480)], Request);
            await Eventually.TrueAsync(() => !stopped.Begun.IsEmpty);
        }

        HeldDrawingEngine engine = new();
        await using HostedServer second = new(_folder, engine);
        await Eventually.TrueAsync(() => second.Part<WorkStore>().CountIn(WorkState.Done) == 1);

        Assert.Equal(2, engine.Photos.Count);
    }

    [Fact]
    public async Task Remove_Waiting_DeletesEveryPhoto()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine(isHolding: true));
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();
        await client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "first" });
        await client.Drawings.StartEditingAsync(id, [Photo(800, 600), Photo(640, 480), Photo(64, 64)], Request);
        Assert.Equal(3, Directory.GetFiles(Path.Combine(_folder.Data, "sources")).Length);

        Assert.True(await client.Drawings.TryRemoveAsync(id));

        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "sources")));
    }

    [Fact]
    public async Task RemoveExpired_WithPhotosOfNoWork_DeletesThem()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        WorkQueue queue = server.Part<WorkQueue>();
        string stray = Path.Combine(_folder.Data, "sources", $"{Guid.NewGuid():D}");
        await File.WriteAllTextAsync(stray, "1");
        await File.WriteAllTextAsync($"{stray}.2", "2");

        queue.RemoveExpired();

        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "sources")));
    }

    /// <summary>Each picture from photos takes minutes, so its limit is its own and counts the pictures.</summary>
    [Fact]
    public async Task Edit_LongerThanTheLimitOfADrawing_IsNotStopped()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        await using HostedServer server = new(_folder, engine, ("Imagery:WorkTimeout", "00:00:00.05"));
        ImageryClient client = server.Client();
        Guid id = Guid.CreateVersion7();
        await client.Drawings.StartEditingAsync(id, [Photo(64, 64)], Request);
        await Eventually.TrueAsync(() => !engine.Begun.IsEmpty);

        await Task.Delay(300);

        Assert.Empty(engine.Stopped);
        Assert.Equal(DrawingState.Drawing, (await client.Drawings.FindAsync(id))!.State);
    }

    [Fact]
    public async Task Edit_LongerThanItsOwnLimit_IsStopped()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine(isHolding: true), ("Imagery:EditingTimeout", "00:00:00.1"));

        DrawingReport report = await server.Client().Drawings.EditAsync([Photo(64, 64)], Request);

        Assert.Equal(ErrorTypes.Timeout, report.Failure!.Type);
    }

    [Fact]
    public async Task StartEditing_WithAModelThatKnowsNoPhotos_NamesTheOneThatDoes()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        ImageryClient client = server.Client();

        ImageryError photos = await RefusalOf(() => client.Drawings.StartEditingAsync(Guid.CreateVersion7(), [Photo(64, 64)], Request with { Model = "flux2-klein-4b" }));

        Assert.Equal(ErrorTypes.Arguments, photos.Type);
        Assert.Contains("qwen-image-edit-2511", photos.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Start_WithAModelThatOnlyEdits_IsRefusedWithoutPointingBackToIt()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        ImageryError words = await RefusalOf(() => server.Client().Drawings.StartAsync(Guid.CreateVersion7(), Request with { Model = "qwen-image-edit-2511" }));

        Assert.Equal(ErrorTypes.Arguments, words.Type);
        Assert.DoesNotContain("qwen-image-edit-2511", words.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartEditing_WithAFileThatIsNoPhoto_SaysWhichOne()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        ImageryError refusal = await RefusalOf(() => server.Client().Drawings.StartEditingAsync(Guid.CreateVersion7(), [Photo(64, 64), "<html>"u8.ToArray()], Request));

        Assert.Equal(ErrorTypes.Arguments, refusal.Type);
        Assert.Contains("Photo 2", refusal.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "arrivals")));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(4, true)]
    [InlineData(1, false)]
    public async Task Put_AFormThatIsNotADrawingFromPhotos_IsRefusedForItsArguments(int photos, bool hasRequest)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        using HttpClient http = server.CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", HostedServer.FolioKey);
        using MultipartFormDataContent body = [];

        if (hasRequest)
            body.Add(new StringContent("""{"prompt":"a car"}""", Encoding.UTF8, "application/json"), "request");

        for (int number = 0; number < photos; number++)
            body.Add(new ByteArrayContent(Photo(64, 64)), "photo", "p.png");

        using HttpResponseMessage response = await http.PutAsync($"/drawings/{Guid.NewGuid()}", body);
        JsonNode refusal = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.Equal((HttpStatusCode.BadRequest, ErrorTypes.Arguments), (response.StatusCode, refusal["type"]!.GetValue<string>()));
        Assert.Contains("'photo'", refusal["hint"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    private static async Task<ImageryError> RefusalOf(Func<Task> ask) => (await Assert.ThrowsAsync<ImageryException>(ask)).Error;

    /// <summary>A photo that is dark all over: what is white on its sheet is not of the photo.</summary>
    private byte[] Photo(int width, int height) => File.ReadAllBytes(_folder.WriteScene("photo.png", width, height, new SKRectI(0, 0, width, height)));
}
