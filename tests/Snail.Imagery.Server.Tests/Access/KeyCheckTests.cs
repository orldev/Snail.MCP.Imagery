using System.Net;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Tests.Access;

/// <summary>Who gets in, and that one client never sees another's drawings.</summary>
public sealed class KeyCheckTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(null)]
    [InlineData("Bearer wrong")]
    [InlineData("Bearer")]
    [InlineData("Basic Zm9saW9LZXkx")]
    [InlineData("folioKey1")]
    public async Task Get_WithoutAKnownKey_IsRefused(string? header)
    {
        await using HostedServer server = new(_folder, new HeldEngine());
        using HttpClient http = server.CreateClient();

        if (header is not null)
            http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", header);

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/nowhere")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task Drawing_OfAnotherClient_IsNotThere()
    {
        await using HostedServer server = new(_folder, new HeldEngine());
        DrawingReport report = await server.Client().DrawAsync(new DrawingRequest { Prompt = "a lemon" });
        ImageryClient other = server.Client(HostedServer.KeynexKey);

        Assert.Null(await other.FindDrawingAsync(report.Id));
        Assert.Null(await other.ReadPictureAsync(report.Id, 1));
        Assert.Null(await other.ReadPictureAsync(report.Id, 1, PictureForm.Preview));
        Assert.False(await other.TryRemoveDrawingAsync(report.Id));
        Assert.NotNull(await server.Client().ReadPictureAsync(report.Id, 1));
    }
}
