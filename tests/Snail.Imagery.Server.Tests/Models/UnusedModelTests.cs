using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Tests.Models;

/// <summary>Which weights nobody needs: those the server may say so of, and those it must not.</summary>
public sealed class UnusedModelTests : IDisposable
{
    private static readonly TimeSpan Month = TimeSpan.FromDays(31);

    private readonly ServerFolder _folder = new();

    private readonly ShiftedTime _time = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task UnusedSince_AMonthAfterTheLastDrawing_IsThatDay()
    {
        _folder.InstallModel(ServerFolder.ZImage);
        await using HostedServer server = Server();
        ImageryClient client = server.Client();
        _time.Shift = TimeSpan.FromDays(10);
        await client.Drawings.DrawAsync(new DrawingRequest { Prompt = "a lemon", Model = ServerFolder.ZImage.Name });
        DateTimeOffset lastUsed = (await FindAsync(client, ServerFolder.ZImage)).LastUsedAt!.Value;

        _time.Shift += TimeSpan.FromDays(29);
        Assert.Null((await FindAsync(client, ServerFolder.ZImage)).UnusedSince);

        _time.Shift += TimeSpan.FromDays(2);
        Assert.Equal(lastUsed, (await FindAsync(client, ServerFolder.ZImage)).UnusedSince);
    }

    [Fact]
    public async Task UnusedSince_OfAModelNobodyUsedYet_CountsFromTheDayItCame()
    {
        _folder.InstallModel(ServerFolder.ZImage);
        await using HostedServer server = Server();

        Assert.Null((await FindAsync(server.Client(), ServerFolder.ZImage)).UnusedSince);

        _time.Shift = Month;

        Assert.InRange((await FindAsync(server.Client(), ServerFolder.ZImage)).UnusedSince!.Value, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow);
    }

    /// <summary>A default model, one a neighbour runs past the server and one that is not there are no room to win.</summary>
    [Fact]
    public async Task UnusedSince_OfAModelSomebodyMayNeed_IsNull()
    {
        _folder.InstallModel(ServerFolder.ZImage);
        await using HostedServer server = Server(("Imagery:Neighbours:0:Name", "cookbook"), ("Imagery:Neighbours:0:Models:0", ServerFolder.ZImage.Name));
        _time.Shift = Month;

        IReadOnlyList<ImageryModel> models = await server.Client().Models.GetAllAsync();

        Assert.All(models, model => Assert.Null(model.UnusedSince));
        Assert.Equal(2, models.Count(model => model.IsInstalled));
    }

    [Fact]
    public async Task GetUnlisted_WithWeightsOfOthersInTheCache_NamesThemTheLargestFirst()
    {
        _folder.InstallModel(ServerFolder.Qwen);
        _folder.InstallAdapter(ServerFolder.Qwen, 10);
        WriteBlob("models--mlx-community--Some--Model", 100);
        WriteBlob("models--a--larger", 200);
        WriteBlob("datasets--a--pictures", 300);
        Directory.CreateDirectory(Path.Combine(_folder.Models, "models--a--empty"));
        await using HostedServer server = Server();

        IReadOnlyList<UnlistedModel> unlisted = await server.Client().Models.GetUnlistedAsync();

        Assert.Equal([new UnlistedModel("a/larger", 200), new UnlistedModel("mlx-community/Some--Model", 100)], unlisted);
    }

    private static async Task<ImageryModel> FindAsync(ImageryClient client, KnownModel model) => (await client.Models.FindAsync(model.Name))!;

    private void WriteBlob(string repository, int bytes) =>
        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(_folder.Models, repository, "blobs")).FullName, "b1"), new byte[bytes]);

    private HostedServer Server(params (string Name, string Value)[] settings) => new(_folder, new HeldDrawingEngine(), settings) { Time = _time };
}
