using System.Net;
using System.Text.Json.Nodes;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Tests.Enlargements;

/// <summary>What cannot be made larger is said at once and in words.</summary>
public sealed class EnlargementRefusalTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("""{"scale":1}""")]
    [InlineData("""{"scale":5}""")]
    [InlineData("""{"scale":2.5}""")]
    [InlineData("""{"model":"nothing"}""")]
    [InlineData("""{"model":"flux2-klein-4b"}""")]
    [InlineData("""{"urgency":"never"}""")]
    [InlineData("not json")]
    [InlineData("null")]
    public async Task Put_ARequestThatIsNotOne_IsRefusedForItsArguments(string request) =>
        await IsRefusedAsync(request, Picture(64, 64), HttpStatusCode.BadRequest, RefusalTypes.Arguments);

    [Fact]
    public async Task Put_AFileThatIsNotAPicture_IsRefusedForItsArguments() =>
        await IsRefusedAsync("{}", "<html>"u8.ToArray(), HttpStatusCode.BadRequest, RefusalTypes.Arguments);

    [Fact]
    public async Task Put_APictureThatWouldBecomeTooLarge_SaysHowLarge()
    {
        _folder.InstallModel(ServerFolder.SeedVr);

        JsonNode refusal = await IsRefusedAsync("""{"scale":3}""", Picture(1500, 1400), HttpStatusCode.BadRequest, RefusalTypes.Arguments);

        Assert.Contains("4500x4200", refusal["error"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Put_WithTheModelNotInstalled_SaysWhichOne()
    {
        JsonNode refusal = await IsRefusedAsync("{}", Picture(64, 64), HttpStatusCode.Conflict, RefusalTypes.NotInstalled);

        Assert.Contains("'seedvr2-3b'", refusal["error"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    private async Task<JsonNode> IsRefusedAsync(string request, byte[] picture, HttpStatusCode status, string type)
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine()) { EnlargementEngine = new HeldEnlargementEngine() };
        using HttpClient http = server.CreateClient();
        using MultipartFormDataContent body = new() { { new StringContent(request), "request" }, { new ByteArrayContent(picture), "picture", "p.png" } };
        http.DefaultRequestHeaders.Authorization = new("Bearer", HostedServer.FolioKey);

        using HttpResponseMessage response = await http.PutAsync($"/enlargements/{Guid.NewGuid()}", body);
        JsonNode refusal = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.Equal((status, type), (response.StatusCode, refusal["type"]!.GetValue<string>()));
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder.Data, "arrivals")));

        return refusal;
    }

    private byte[] Picture(int width, int height) => File.ReadAllBytes(_folder.WriteScene("sent.png", width, height));
}
