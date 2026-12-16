using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Snail.Imagery.Server.Domain.Embeddings;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.Imagery.Server.Tests.Embeddings;

/// <summary>How a batch gets its turn beside the line of work, and what it hears when it gets none.</summary>
public sealed class EmbeddingFlowTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    public EmbeddingFlowTests()
    {
        _folder.InstallModel(ServerFolder.SigLip);
        _folder.InstallModel(ServerFolder.Qwen);
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Embed_WhileADrawingFromWordsRuns_DoesNotWaitForIt()
    {
        HeldDrawingEngine drawing = new(isHolding: true);
        await using HostedServer server = new(_folder, drawing) { EmbeddingEngine = new HeldEmbeddingEngine() };
        ImageryClient client = server.Client();
        await client.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "a lemon" });
        await Eventually.TrueAsync(() => !drawing.Begun.IsEmpty);

        EmbeddingReport report = await client.Embeddings.EmbedAsync([Picture()]);

        Assert.Single(report.Embeddings);
    }

    /// <summary>The second drawing waits already when the batch comes, and still the batch goes between the two.</summary>
    [Fact]
    public async Task Embed_WhileDrawingsFromPhotosRun_GoesBetweenThem()
    {
        HeldDrawingEngine drawing = new(isHolding: true);
        HeldEmbeddingEngine embedding = new(isHolding: true);
        await using HostedServer server = new(_folder, drawing) { EmbeddingEngine = embedding };
        ImageryClient client = server.Client();
        await client.Drawings.StartEditingAsync(Guid.CreateVersion7(), [Picture()], new DrawingRequest { Prompt = "first" });
        await client.Drawings.StartEditingAsync(Guid.CreateVersion7(), [Picture()], new DrawingRequest { Prompt = "second" });
        await Eventually.TrueAsync(() => drawing.Begun.Count == 1);

        Task<EmbeddingReport> batch = client.Embeddings.EmbedAsync([Picture()]);
        await Task.Delay(300);
        Assert.Empty(embedding.Begun);

        drawing.LetGo();
        await Eventually.TrueAsync(() => embedding.Begun.Count == 1);
        await Task.Delay(300);
        Assert.Single(drawing.Begun);

        embedding.LetGo();
        await batch;
        await Eventually.TrueAsync(() => drawing.Begun.Count == 2);
    }

    [Fact]
    public async Task Embed_WhileADrawingFromPhotosDoesNotEnd_IsToldTheServerIsBusy()
    {
        HeldDrawingEngine drawing = new(isHolding: true);
        await using HostedServer server = new(_folder, drawing) { EmbeddingEngine = new HeldEmbeddingEngine(), Time = new HurriedTime() };
        await server.Client().Drawings.StartEditingAsync(Guid.CreateVersion7(), [Picture()], new DrawingRequest { Prompt = "a car" });
        await Eventually.TrueAsync(() => !drawing.Begun.IsEmpty);

        await IsRefusedAsync(server, Form(1), HttpStatusCode.ServiceUnavailable, RefusalTypes.Busy);
    }

    /// <summary>A batch that hangs would keep every drawing from photos waiting.</summary>
    [Fact]
    public async Task Embed_ThatDoesNotEnd_IsStoppedAndGivesTheMemoryBack()
    {
        HeldEmbeddingEngine embedding = new(isHolding: true);
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EmbeddingEngine = embedding, Time = new HurriedTime() };

        await IsRefusedAsync(server, Form(1), HttpStatusCode.InternalServerError, RefusalTypes.Timeout);

        DrawingReport edited = await server.Client().Drawings.EditAsync([Picture()], new DrawingRequest { Prompt = "a car" });
        Assert.Single(embedding.Stopped);
        Assert.Equal(DrawingState.Drawn, edited.State);
    }

    [Fact]
    public async Task Embed_Cancelled_StopsTheProgramAndDeletesThePictures()
    {
        using CancellationTokenSource source = new();
        HeldEmbeddingEngine embedding = new(isHolding: true);
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EmbeddingEngine = embedding };

        Task<EmbeddingReport> batch = server.Client().Embeddings.EmbedAsync([Picture()], cancellationToken: source.Token);
        await Eventually.TrueAsync(() => !embedding.Begun.IsEmpty);
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => batch);
        await Eventually.TrueAsync(() => !embedding.Stopped.IsEmpty && Directory.GetFiles(Path.Combine(_folder.Data, "arrivals")).Length == 0);
    }

    [Fact]
    public async Task Embed_WhenTheProgramFails_SaysWhy()
    {
        HeldEmbeddingEngine embedding = new() { Instead = new EmbeddedBatch([], new ImageryRefusal("It broke.", null, RefusalTypes.Engine)) };
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EmbeddingEngine = embedding };

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().Embeddings.EmbedAsync([Picture()]));

        Assert.Equal(RefusalTypes.Engine, refused.Refusal.Type);
        Assert.Null((await server.Client().Models.FindAsync("siglip2-base-224"))!.LastUsedAt);
    }

    [Theory]
    [InlineData("""{"model":"nothing"}""")]
    [InlineData("""{"model":"birefnet"}""")]
    [InlineData("not json")]
    [InlineData("null")]
    public async Task Post_ARequestThatIsNotOne_IsRefusedForItsArguments(string request)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EmbeddingEngine = new HeldEmbeddingEngine() };

        await IsRefusedAsync(server, Form(1, request), HttpStatusCode.BadRequest, RefusalTypes.Arguments);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(EmbeddingLimits.MostPictures + 1)]
    public async Task Post_TooFewOrTooManyPictures_IsRefusedForItsArguments(int count)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EmbeddingEngine = new HeldEmbeddingEngine() };

        await IsRefusedAsync(server, Form(count), HttpStatusCode.BadRequest, RefusalTypes.Arguments);
    }

    [Fact]
    public async Task Post_WithTheModelNotInstalled_SaysWhichOne()
    {
        _folder.RemoveModel(ServerFolder.SigLip);
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EmbeddingEngine = new HeldEmbeddingEngine() };

        JsonNode refusal = await IsRefusedAsync(server, Form(1), HttpStatusCode.Conflict, RefusalTypes.NotInstalled);

        Assert.Contains("'siglip2-base-224'", refusal["error"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>Words need the memory as pictures do: they wait for a drawing from photos as well.</summary>
    [Fact]
    public async Task EmbedText_WhileADrawingFromPhotosRuns_WaitsForItsEnd()
    {
        HeldDrawingEngine drawing = new(isHolding: true);
        HeldEmbeddingEngine embedding = new();
        await using HostedServer server = new(_folder, drawing) { EmbeddingEngine = embedding };
        ImageryClient client = server.Client();
        await client.Drawings.StartEditingAsync(Guid.CreateVersion7(), [Picture()], new DrawingRequest { Prompt = "a car" });
        await Eventually.TrueAsync(() => drawing.Begun.Count == 1);

        Task<EmbeddingReport> asked = client.Embeddings.EmbedTextAsync(new TextEmbeddingRequest { Texts = ["a red dress"] });
        await Task.Delay(300);
        Assert.Empty(embedding.BegunTexts);

        drawing.LetGo();

        Assert.Single((await asked).Embeddings);
    }

    /// <summary>curl -d names the JSON it sends a form, and it is read as what it is.</summary>
    [Theory]
    [InlineData("application/json")]
    [InlineData("application/x-www-form-urlencoded")]
    public async Task Post_WordsAsJson_AreReadWhateverTheyAreCalled(string type)
    {
        HeldEmbeddingEngine embedding = new();
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EmbeddingEngine = embedding };
        using HttpClient http = server.CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", HostedServer.FolioKey);
        using StringContent body = new("""{"texts":["a red dress","красное платье"]}""", Encoding.UTF8, type);

        using HttpResponseMessage response = await http.PostAsync("/embeddings", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["a red dress", "красное платье"], Assert.Single(embedding.BegunTexts).Texts);
        Assert.EndsWith("text_model_fp16.onnx", embedding.BegunTexts.First().Network, StringComparison.Ordinal);
        Assert.EndsWith("tokenizer.model", embedding.BegunTexts.First().Vocabulary, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"texts":[]}""")]
    [InlineData("""{"texts":null}""")]
    [InlineData("""{"texts":["a red dress"," "]}""")]
    [InlineData("""{"texts":["a red dress",null]}""")]
    [InlineData("""{"texts":["a red dress"],"model":"birefnet"}""")]
    public async Task Post_WordsThatAreNone_IsRefusedForItsArguments(string body)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EmbeddingEngine = new HeldEmbeddingEngine() };

        await IsRefusedAsync(server, new StringContent(body), HttpStatusCode.BadRequest, RefusalTypes.Arguments);
    }

    [Theory]
    [InlineData(EmbeddingLimits.MostTexts + 1, 10, "65 texts")]
    [InlineData(2, EmbeddingLimits.MostTextLength + 1, "Text 1 has 1001 characters")]
    public async Task Post_TooManyOrTooLongTexts_SaysWhich(int count, int length, string expected)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EmbeddingEngine = new HeldEmbeddingEngine() };
        string texts = string.Join(',', Enumerable.Repeat($"\"{new string('a', length)}\"", count));

        JsonNode refusal = await IsRefusedAsync(server, new StringContent($$"""{"texts":[{{texts}}]}"""), HttpStatusCode.BadRequest, RefusalTypes.Arguments);

        Assert.Contains(expected, refusal["error"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    /// <summary>The client writes other letters than English ones in six characters each, and so large a batch still fits.</summary>
    [Fact]
    public async Task EmbedText_TheLargestBatch_IsTaken()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EmbeddingEngine = new HeldEmbeddingEngine() };
        string[] texts = [.. Enumerable.Repeat(new string('ж', EmbeddingLimits.MostTextLength), EmbeddingLimits.MostTexts)];

        EmbeddingReport report = await server.Client().Embeddings.EmbedTextAsync(new TextEmbeddingRequest { Texts = texts });

        Assert.Equal(EmbeddingLimits.MostTexts, report.Embeddings.Count);
    }

    private static async Task<JsonNode> IsRefusedAsync(HostedServer server, HttpContent body, HttpStatusCode status, string type)
    {
        using HttpClient http = server.CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", HostedServer.FolioKey);

        using (body)
        {
            using HttpResponseMessage response = await http.PostAsync("/embeddings", body);
            JsonNode refusal = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

            Assert.Equal((status, type), (response.StatusCode, refusal["type"]!.GetValue<string>()));

            return refusal;
        }
    }

    private MultipartFormDataContent Form(int count, string request = "{}")
    {
        MultipartFormDataContent form = new() { { new StringContent(request), "request" } };
        byte[] picture = Picture();

        for (int number = 0; number < count; number++)
            form.Add(new ByteArrayContent(picture), "picture", "picture");

        return form;
    }

    private byte[] Picture() => File.ReadAllBytes(_folder.WriteScene("sent.png", 320, 240));
}
