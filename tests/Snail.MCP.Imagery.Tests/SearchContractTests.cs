using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Application.Embeddings;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Tests;

/// <summary>Finding pictures and saving their vectors, over the whole way to the Imagery server and back.</summary>
/// <remarks>The network in the place of the real one sees nothing but the mean colour: a light picture is the opposite of a dark one, and any words are nearer to the light.</remarks>
[Collection(ImageryCollection.Name)]
public sealed class SearchContractTests(ImageryServerProgram imagery)
{
    [Fact]
    public async Task SearchAndEmbed_AsListed_NameTheLimitsOfTheCode()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        JsonElement search = await ParametersOfAsync(client, "imagery_search");
        JsonElement embed = await ParametersOfAsync(client, "imagery_embed");

        Assert.Contains($"Up to {PictureSet.MaxPictures} pictures", Said(search, "pictures"), StringComparison.Ordinal);
        Assert.Contains($"Up to {PictureSet.MaxPictures} pictures", Said(embed, "pictures"), StringComparison.Ordinal);
        Assert.Contains($"up to {EmbeddingLimits.MaxTextLength} characters", Said(search, "words"), StringComparison.Ordinal);
        Assert.Contains($"1 to {SearchParameters.MaxFound}", Said(search, "most"), StringComparison.Ordinal);
        Assert.Contains($"up to {EmbeddingLimits.MaxTexts} of up to {EmbeddingLimits.MaxTextLength} characters", Said(embed, "texts"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Search_ByWordsInAFolder_PutsTheNearestFirstAndNamesTheUnread()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string night = imagery.WriteNight("words/a-night.png");
        string day = imagery.WriteScene("words/below/day.png");
        string broken = imagery.WriteText("words/broken.jpg");
        imagery.WriteText("words/notes.txt");

        CallToolResult answer = await client.CallToolAsync("imagery_search", Searching(Path.GetDirectoryName(night)!, ("words", "a red dress")));
        JsonNode? result = answer.Data()?["result"];

        Assert.True(answer.IsOk(), answer.Text());
        Assert.StartsWith("job://imagery/search/", answer.Report()!.Uri, StringComparison.Ordinal);
        Assert.Equal([day, night], FilesOf(result!["pictures"]!));
        Assert.Equal(broken, Assert.Single(FilesOf(result["unread"]!)));
        Assert.Equal((2, 1), (result["compared"]!.GetValue<int>(), result["unreadInAll"]!.GetValue<int>()));
    }

    [Fact]
    public async Task Search_ByAPicture_LeavesItOutAndFindsTheOneLikeIt()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string like = imagery.WriteScene("like/day.png");
        string twin = imagery.WriteScene("like/twin.png");
        imagery.WriteNight("like/night.png");

        CallToolResult answer = await client.CallToolAsync("imagery_search", Searching(Path.GetDirectoryName(like)!, ("like", like), ("most", 1)));
        JsonNode? found = Assert.Single(answer.Data()!["result"]!["pictures"]!.AsArray());

        Assert.Equal(twin, found!["file"]!.GetValue<string>());
        Assert.Equal(1, found["similarity"]!.GetValue<double>(), 0.001);
        Assert.Equal(2, answer.Data()!["result"]!["compared"]!.GetValue<int>());
    }

    /// <summary>Each session has a server of its own, so what one has made has to be there for the next.</summary>
    [Fact]
    public async Task Search_InAFolderSeenBefore_SendsOnlyWhatIsNew()
    {
        string folder = Path.GetDirectoryName(imagery.WriteNight("again/night.png"))!;
        string day = imagery.WriteScene("again/day.png");

        (int Compared, int Sent) first = await CountsAsync(folder);
        (int Compared, int Sent) again = await CountsAsync(folder);
        File.SetLastWriteTimeUtc(day, DateTime.UtcNow.AddMinutes(1));
        (int Compared, int Sent) changed = await CountsAsync(folder);

        Assert.Equal([(2, 2), (2, 0), (2, 1)], [first, again, changed]);
    }

    /// <summary>More pictures than one batch holds: the nearest may be in the last of them.</summary>
    [Fact]
    public async Task Search_AmongMoreThanABatch_ComparesThemAll()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string folder = Path.GetDirectoryName(imagery.WriteNight("many/night-000.png"))!;
        string last = imagery.WriteScene("many/z-day.png");

        for (int number = 1; number <= EmbeddingLimits.MaxPictures; number++)
            File.Copy(Path.Combine(folder, "night-000.png"), Path.Combine(folder, $"night-{number:000}.png"), overwrite: true);

        CallToolResult answer = await client.CallToolAsync("imagery_search", Searching(folder, ("words", "a red dress"), ("most", 1)));

        Assert.Equal(EmbeddingLimits.MaxPictures + 2, answer.Data()!["result"]!["compared"]!.GetValue<int>());
        Assert.Equal(last, Assert.Single(FilesOf(answer.Data()!["result"]!["pictures"]!)));
    }

    [Theory]
    [InlineData(null, null, 10)]
    [InlineData("a dress", "scene", 10)]
    [InlineData(null, "/tmp/there-is-none.png", 10)]
    [InlineData("a dress", null, 0)]
    [InlineData("a dress", null, SearchParameters.MaxFound + 1)]
    public async Task Search_AskedForWhatCannotBe_IsRefusedForIt(string? words, string? like, int most)
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string scene = imagery.WriteScene("asked/scene.png");

        CallToolResult refused = await client.CallToolAsync(
            "imagery_search",
            new Dictionary<string, object?> { ["pictures"] = new[] { scene }, ["words"] = words, ["like"] = like == "scene" ? scene : like, ["most"] = most });

        Assert.Equal("arguments", refused.Type());
    }

    [Fact]
    public async Task Search_WhereThereIsNoPicture_SaysSo()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string folder = Path.GetDirectoryName(imagery.WriteText("none/notes.txt"))!;

        CallToolResult empty = await client.CallToolAsync("imagery_search", Searching(folder, ("words", "a dress")));
        CallToolResult missing = await client.CallToolAsync("imagery_search", Searching(Path.Combine(folder, "gone"), ("words", "a dress")));
        CallToolResult broken = await client.CallToolAsync("imagery_search", Searching(imagery.WriteText("none/broken.png"), ("words", "a dress")));

        Assert.Equal(("arguments", "arguments", "arguments"), (empty.Type(), missing.Type(), broken.Type()));
    }

    [Fact]
    public async Task Embed_PicturesAndTexts_SavesTheirVectorsWithTheModelThatMadeThem()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string file = Path.Combine(imagery.Pictures, "vectors", "all.json");
        string[] pictures = [imagery.WriteScene("embedded/day.png"), imagery.WriteText("embedded/broken.png")];

        CallToolResult answer = await client.CallToolAsync("imagery_embed", new Dictionary<string, object?> { ["file"] = file, ["pictures"] = pictures, ["texts"] = new[] { "a red dress", "красное платье" } });
        JsonNode result = answer.Data()!["result"]!;
        JsonNode kept = JsonNode.Parse(await File.ReadAllTextAsync(file))!;

        Assert.StartsWith("job://imagery/embed/", answer.Report()!.Uri, StringComparison.Ordinal);
        Assert.Equal((file, 1, 2, 768), (result["file"]!.GetValue<string>(), result["pictures"]!.GetValue<int>(), result["texts"]!.GetValue<int>(), result["dimensions"]!.GetValue<int>()));
        Assert.Equal(pictures[1], Assert.Single(FilesOf(result["unread"]!)));
        Assert.Equal("siglip2-base-224", kept["model"]!.GetValue<string>());
        Assert.Equal(result["revision"]!.GetValue<string>(), kept["revision"]!.GetValue<string>());
        Assert.Equal(pictures[0], kept["pictures"]![0]!["file"]!.GetValue<string>());
        Assert.Equal(["a red dress", "красное платье"], kept["texts"]!.AsArray().Select(text => text!["text"]!.GetValue<string>()));
        Assert.Equal(1, kept["texts"]![1]!["vector"]!.AsArray().Sum(number => Math.Pow(number!.GetValue<double>(), 2)), 0.001);
    }

    [Theory]
    [InlineData("/tmp/vectors.png", true, null)]
    [InlineData("vectors.json", true, null)]
    [InlineData("/tmp/vectors.json", false, null)]
    [InlineData("/tmp/vectors.json", true, "flux2-klein-4b")]
    public async Task Embed_OfNothingOrToNoFile_IsRefusedForIt(string file, bool hasTexts, string? model)
    {
        await using McpClient client = await imagery.ConnectedAsync();

        CallToolResult refused = await client.CallToolAsync("imagery_embed", new Dictionary<string, object?> { ["file"] = file, ["texts"] = hasTexts ? ["a dress"] : Array.Empty<string>(), ["model"] = model });

        Assert.Equal("arguments", refused.Type());
    }

    /// <summary>Up to 100,000 characters the server refuses, and past them the client library does before sending: the caller sees one kind of answer.</summary>
    [Theory]
    [InlineData(EmbeddingLimits.MaxTextLength + 1)]
    [InlineData(100_001)]
    public async Task Embed_OfATextTooLong_IsRefusedWhoeverNoticesIt(int length)
    {
        await using McpClient client = await imagery.ConnectedAsync();
        Dictionary<string, object?> asked = new() { ["file"] = Path.Combine(imagery.Pictures, "never.json"), ["texts"] = new[] { new string('x', length) } };

        CallToolResult refused = await client.CallToolAsync("imagery_embed", asked);

        Assert.Equal("arguments", refused.Type());
        Assert.Contains($"{length}", refused.Text(), StringComparison.Ordinal);
    }

    private async Task<(int Compared, int Sent)> CountsAsync(string folder)
    {
        await using McpClient client = await imagery.ConnectedAsync();
        CallToolResult answer = await client.CallToolAsync("imagery_search", Searching(folder, ("words", "a red dress")));
        JsonNode result = answer.Data()!["result"]!;

        return (result["compared"]!.GetValue<int>(), result["sent"]!.GetValue<int>());
    }

    private static IEnumerable<string> FilesOf(JsonNode pictures) => pictures.AsArray().Select(picture => picture!["file"]!.GetValue<string>());

    private static Dictionary<string, object?> Searching(string pictures, params (string Name, object Value)[] others)
    {
        Dictionary<string, object?> arguments = new() { ["pictures"] = new[] { pictures } };

        foreach ((string name, object value) in others)
            arguments[name] = value;

        return arguments;
    }

    private static async Task<JsonElement> ParametersOfAsync(McpClient client, string tool) =>
        (await client.ListToolsAsync()).Single(listed => listed.Name == tool).ProtocolTool.InputSchema.GetProperty("properties");

    private static string Said(JsonElement parameters, string name) => parameters.GetProperty(name).GetProperty("description").GetString()!;
}
