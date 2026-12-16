using System.Net;
using System.Text.Json.Nodes;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.Imagery.Server.Tests.Cutouts;

/// <summary>What cannot be cut out is said at once and in words, whatever came instead of a picture.</summary>
public sealed class CutoutRefusalTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    public CutoutRefusalTests()
    {
        _folder.InstallModel(ServerFolder.BiRefNet);
        _folder.InstallModel(ServerFolder.Sam);
    }

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("""{"boxes":null}""")]
    [InlineData("""{"boxes":[null]}""")]
    [InlineData("""{"boxes":[{"left":0.5,"top":0.1,"right":0.4,"bottom":0.9}]}""")]
    [InlineData("""{"boxes":[{"left":-0.1,"top":0.1,"right":0.4,"bottom":0.9}]}""")]
    [InlineData("""{"boxes":[{"left":0.1,"top":0.1,"right":0.4,"bottom":90}]}""")]
    [InlineData("""{"boxes":[{"left":0.1}]}""")]
    [InlineData("""{"model":"nothing"}""")]
    [InlineData("""{"model":"flux2-klein-4b"}""")]
    [InlineData("""{"model":"sam-vit-b"}""")]
    [InlineData("""{"model":"birefnet-lite","boxes":[{"left":0.1,"top":0.1,"right":0.4,"bottom":0.9}]}""")]
    [InlineData("""{"urgency":"never"}""")]
    [InlineData("not json")]
    [InlineData("null")]
    public async Task Put_ARequestThatIsNotOne_IsRefusedForItsArguments(string request)
    {
        using MultipartFormDataContent body = new() { { new StringContent(request), "request" }, { Picture(64, 64), "picture", "p.png" } };

        await IsRefusedAsync(body, HttpStatusCode.BadRequest, RefusalTypes.Arguments);
    }

    [Fact]
    public async Task Put_TooManyBoxes_IsRefusedForItsArguments()
    {
        string boxes = string.Join(',', Enumerable.Repeat("""{"left":0.1,"top":0.1,"right":0.4,"bottom":0.9}""", CutoutLimits.MostBoxes + 1));
        using MultipartFormDataContent body = new() { { new StringContent($$"""{"boxes":[{{boxes}}]}"""), "request" }, { Picture(64, 64), "picture", "p.png" } };

        await IsRefusedAsync(body, HttpStatusCode.BadRequest, RefusalTypes.Arguments);
    }

    [Fact]
    public async Task Put_AFileThatIsNotAPicture_IsRefusedForItsArguments()
    {
        using MultipartFormDataContent body = new() { { new StringContent("<html>"), "picture", "p.png" } };

        await IsRefusedAsync(body, HttpStatusCode.BadRequest, RefusalTypes.Arguments);
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "arrivals")));
    }

    [Fact]
    public async Task Put_APictureTooSmall_IsRefusedForItsArguments()
    {
        using MultipartFormDataContent body = new() { { Picture(64, ImageryLimits.LeastPictureSide - 1), "picture", "p.png" } };

        await IsRefusedAsync(body, HttpStatusCode.BadRequest, RefusalTypes.Arguments);
    }

    [Fact]
    public async Task Put_WithoutAPicture_IsRefusedForItsArguments()
    {
        using MultipartFormDataContent body = new() { { new StringContent("{}"), "request" } };

        await IsRefusedAsync(body, HttpStatusCode.BadRequest, RefusalTypes.Arguments);
    }

    [Fact]
    public async Task Put_ABodyThatIsNotAForm_SaysHowToSendIt()
    {
        using ByteArrayContent body = new([1, 2, 3]);

        JsonNode refusal = await IsRefusedAsync(body, HttpStatusCode.BadRequest, RefusalTypes.Arguments);

        Assert.Contains("multipart/form-data", refusal["hint"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Put_WithTheUsualModelNotInstalled_SaysWhichOne()
    {
        using MultipartFormDataContent body = new() { { Picture(64, 64), "picture", "p.png" } };

        JsonNode refusal = await IsRefusedAsync(body, HttpStatusCode.Conflict, RefusalTypes.NotInstalled);

        Assert.Contains("'birefnet'", refusal["error"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    private async Task<JsonNode> IsRefusedAsync(HttpContent body, HttpStatusCode status, string type)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { CutoutEngine = new HeldCutoutEngine() };
        using HttpClient http = server.CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", HostedServer.FolioKey);

        using HttpResponseMessage response = await http.PutAsync($"/cutouts/{Guid.NewGuid()}", body);
        JsonNode refusal = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.Equal((status, type), (response.StatusCode, refusal["type"]!.GetValue<string>()));

        return refusal;
    }

    private ByteArrayContent Picture(int width, int height) => new(File.ReadAllBytes(_folder.WriteScene("sent.png", width, height)));
}
