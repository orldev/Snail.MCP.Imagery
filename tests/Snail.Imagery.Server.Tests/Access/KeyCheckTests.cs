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
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        using HttpClient http = server.CreateClient();

        if (header is not null)
            http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", header);

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/nowhere")).StatusCode);
    }

    /// <summary>launchd and the checks that watch the server have no key: the health of the server is open to them.</summary>
    [Fact]
    public async Task GetHealth_WithoutAKey_IsAnswered()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        using HttpClient http = server.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task Drawing_OfAnotherClient_IsNotThere()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        DrawingReport report = await server.Client().Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon" });
        ImageryClient other = server.Client(HostedServer.KeynexKey);

        Assert.Null(await other.Drawings.FindAsync(report.Id));
        Assert.Null(await other.Drawings.ReadPictureAsync(report.Id, 1));
        Assert.Null(await other.Drawings.ReadPictureAsync(report.Id, 1, PictureVariant.Preview));
        Assert.False(await other.Drawings.TryRemoveAsync(report.Id));
        Assert.NotNull(await server.Client().Drawings.ReadPictureAsync(report.Id, 1));
    }
}
