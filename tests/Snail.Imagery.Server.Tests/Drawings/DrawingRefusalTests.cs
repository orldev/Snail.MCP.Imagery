using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Domain.Line;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Tests.Drawings;

/// <summary>What the server refuses, and that every refusal has the body a client can act on.</summary>
public sealed class DrawingRefusalTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    public static TheoryData<DrawingRequest> Impossible =>
    [
        new DrawingRequest { Prompt = " " },
        new DrawingRequest { Prompt = new string('a', DrawingLimits.MostPromptLength + 1) },
        new DrawingRequest { Prompt = "a", Model = "sdxl" },
        new DrawingRequest { Prompt = "a", Width = 250 },
        new DrawingRequest { Prompt = "a", Width = 240 },
        new DrawingRequest { Prompt = "a", Height = 2064 },
        new DrawingRequest { Prompt = "a", Steps = 0 },
        new DrawingRequest { Prompt = "a", Steps = DrawingLimits.MostSteps + 1 },
        new DrawingRequest { Prompt = "a", Seeds = [1, 1] },
        new DrawingRequest { Prompt = "a", Seeds = [-1] },
        new DrawingRequest { Prompt = "a", Seeds = [1, 2, 3, 4, 5, 6, 7, 8, 9] }
    ];

    [Theory]
    [MemberData(nameof(Impossible))]
    public async Task StartDrawing_ThatCannotBeDrawn_IsRefusedForItsArguments(DrawingRequest request)
    {
        HeldDrawingEngine engine = new();
        await using HostedServer server = new(_folder, engine);

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().Drawings.StartAsync(Guid.CreateVersion7(), request));

        Assert.Equal((HttpStatusCode.BadRequest, RefusalTypes.Arguments), (refused.StatusCode, refused.Refusal.Type));
        Assert.Empty(engine.Begun);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("""{"prompt":null}""")]
    [InlineData("""{"prompt":"a","seeds":null}""")]
    [InlineData("""{"prompt":"a","seeds":["x"]}""")]
    [InlineData("""{"prompt":"a","width":99999999999}""")]
    [InlineData("""{"prompt":"a","urgency":"now"}""")]
    [InlineData("""{"prompt":"a","urgency":99}""")]
    public async Task Put_ABodyThatIsNotADrawing_IsRefusedForItsArguments(string body)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        JsonNode refusal = await SentAsync(server, HttpMethod.Put, $"/drawings/{Guid.NewGuid()}", HttpStatusCode.BadRequest, body);

        Assert.Equal(RefusalTypes.Arguments, refusal["type"]!.GetValue<string>());
    }

    /// <summary>What is left out of the body has the value the library documents, not nothing.</summary>
    [Fact]
    public async Task Put_WithOnlyAPrompt_IsDrawnTheUsualWay()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        string address = $"/drawings/{Guid.NewGuid()}";

        JsonNode asked = await SentAsync(server, HttpMethod.Put, address, HttpStatusCode.Accepted, """{"prompt":"a lemon"}""");
        await Eventually.TrueAsync(() => server.Part<LineStore>().CountIn(WorkState.Done) == 1);
        JsonNode drawn = await SentAsync(server, HttpMethod.Get, address, HttpStatusCode.OK);

        Assert.Equal("normal", asked["urgency"]!.GetValue<string>());
        Assert.Equal((1024, 1024), (drawn["pictures"]![0]!["width"]!.GetValue<int>(), drawn["pictures"]![0]!["height"]!.GetValue<int>()));
    }

    /// <summary>curl -d calls what it sends a form, and the README draws with it.</summary>
    [Fact]
    public async Task Put_JsonThatCurlCallsAForm_IsReadAsJson()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        using HttpClient http = server.CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", HostedServer.FolioKey);
        using StringContent body = new("""{"prompt":"a lemon"}""", Encoding.UTF8, "application/x-www-form-urlencoded");

        using HttpResponseMessage response = await http.PutAsync($"/drawings/{Guid.NewGuid()}", body);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("51")]
    [InlineData("soon")]
    [InlineData("NaN")]
    public async Task Get_WithAWaitThatIsNotOne_IsRefusedForItsArguments(string wait)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        JsonNode refusal = await SentAsync(server, HttpMethod.Get, $"/drawings/{Guid.NewGuid()}?wait={wait}", HttpStatusCode.BadRequest);

        Assert.Equal(RefusalTypes.Arguments, refusal["type"]!.GetValue<string>());
    }

    /// <summary>An address that is not there is not a drawing that is not there: the client tells them apart by the type.</summary>
    [Theory]
    [InlineData("/orders/1")]
    [InlineData("/drawings/not-a-guid")]
    public async Task Get_AnUnknownAddress_IsRefusedForItsArguments(string address)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());

        JsonNode refusal = await SentAsync(server, HttpMethod.Get, address, HttpStatusCode.NotFound);

        Assert.Equal(RefusalTypes.Arguments, refusal["type"]!.GetValue<string>());
    }

    [Fact]
    public async Task StartDrawing_WithAModelThatIsNotInstalled_SaysSo()
    {
        using ServerFolder empty = new(hasModel: false);
        await using HostedServer server = new(empty, new HeldDrawingEngine());

        ImageryException refused = await Assert.ThrowsAsync<ImageryException>(() => server.Client().Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "a lemon" }));

        Assert.Equal(RefusalTypes.NotInstalled, refused.Refusal.Type);
    }

    private static async Task<JsonNode> SentAsync(HostedServer server, HttpMethod method, string address, HttpStatusCode expected, string? body = null)
    {
        using HttpClient http = server.CreateClient();
        using HttpRequestMessage request = new(method, address) { Headers = { Authorization = new("Bearer", HostedServer.FolioKey) } };

        if (body is not null)
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");

        using HttpResponseMessage response = await http.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);

        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
    }
}
