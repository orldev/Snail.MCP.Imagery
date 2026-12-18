using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Snail.MCP.Imagery.Application.Batches;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.MCP.Imagery.Tests;

/// <summary>The same done to many pictures in one call, over the whole way to the Imagery server and back.</summary>
[Collection(ImageryCollection.Name)]
public sealed class BatchContractTests(ImageryServerProgram imagery)
{
    [Theory]
    [InlineData("imagery_remove_background_batch")]
    [InlineData("imagery_enlarge_batch")]
    public async Task Batch_AsListed_NamesTheLimitsOfTheCode(string tool)
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        Tool listed = (await client.ListToolsAsync()).Single(known => known.Name == tool).ProtocolTool;
        string pictures = listed.InputSchema.GetProperty("properties").GetProperty("pictures").GetProperty("description").GetString()!;

        Assert.Contains($"Up to {BatchLimits.MaxPictures} pictures", pictures, StringComparison.Ordinal);
        Assert.Contains($"the first {BatchLimits.MaxNamed} results", listed.Description, StringComparison.Ordinal);
        Assert.Contains($"up to {BatchLimits.MaxShown} of them", listed.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GenerateMany_AsListed_NamesTheLimitsOfTheCode()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        Tool listed = (await client.ListToolsAsync()).Single(known => known.Name == "imagery_generate_batch").ProtocolTool;
        JsonElement parameters = listed.InputSchema.GetProperty("properties");
        string side = $"a multiple of {DrawingLimits.SideStep} from {DrawingLimits.MinSide} to {DrawingLimits.MaxSide}; {DrawingLimits.DefaultSide} when not given";

        Assert.Contains($"1 to {BatchLimits.MaxDrawings}, each", Said(parameters, "drawings"), StringComparison.Ordinal);
        Assert.Contains($"up to {DrawingLimits.MaxPromptLength} characters", Said(parameters, "drawings"), StringComparison.Ordinal);
        Assert.Contains($"1 to {DrawingLimits.MaxSeeds}", Said(parameters, "count"), StringComparison.Ordinal);
        Assert.Contains(side, Said(parameters, "width"), StringComparison.Ordinal);
        Assert.Contains(side, Said(parameters, "height"), StringComparison.Ordinal);
        Assert.Contains($"the first {BatchLimits.MaxNamed} results", listed.Description, StringComparison.Ordinal);
        Assert.Contains($"up to {BatchLimits.MaxShown} of them", listed.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GenerateMany_OfDifferentPrompts_SavesEachUnderItsName()
    {
        string folder = Path.Combine(imagery.Pictures, "drawn");

        CallToolResult answer = await GenerateThreeAsync(folder);
        JsonNode result = answer.Data()!["result"]!;

        Assert.True(answer.IsOk(), answer.Text());
        Assert.StartsWith("job://imagery/generate/", answer.Report()!.Uri, StringComparison.Ordinal);
        Assert.Equal((2, 0, 1), CountsOf(result));
        Assert.Equal(["lemon.png", "fruit/pear.png", "fruit/pear-2.png"], FilesOf(result).Select(file => Path.GetRelativePath(folder, file)));
        Assert.All(FilesOf(result), file => Assert.True(File.Exists(file)));
    }

    [Fact]
    public async Task GenerateMany_WithOneThatTheEngineFails_SaysWhyItFailed()
    {
        JsonNode failed = (await GenerateThreeAsync(Path.Combine(imagery.Pictures, "drawn-failed"))).Data()!["result"]!["failed"]![0]!;

        Assert.Equal(("broken", "engine"), (failed["name"]!.GetValue<string>(), failed["type"]!.GetValue<string>()));
        Assert.Contains("out of memory", failed["reason"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GenerateMany_OfDifferentPrompts_ShowsWhatItSaved()
    {
        CallToolResult answer = await GenerateThreeAsync(Path.Combine(imagery.Pictures, "drawn-shown"));
        JsonNode result = answer.Data()!["result"]!;

        Assert.Equal(FilesOf(result), result["shown"]!.AsArray().Select(file => file!.GetValue<string>()));
        Assert.Equal(3, answer.Content.OfType<ImageContentBlock>().Count());
    }

    /// <summary>A lemon, a drawing the engine fails, and two pears in a folder below.</summary>
    private async Task<CallToolResult> GenerateThreeAsync(string folder)
    {
        await using McpClient client = await imagery.ConnectedAsync();
        object[] drawings =
        [
            new { name = "lemon", prompt = "a lemon" },
            new { name = "broken", prompt = "fail" },
            new { name = "fruit/pear.png", prompt = "a pear", seeds = new[] { 5, 9 } }
        ];

        return await client.CallToolAsync("imagery_generate_batch", new Dictionary<string, object?> { ["drawings"] = drawings, ["folder"] = folder });
    }

    private static IEnumerable<string> FilesOf(JsonNode result) =>
        result["done"]!.AsArray().SelectMany(drawing => drawing!["pictures"]!.AsArray()).Select(picture => picture!["file"]!.GetValue<string>());

    /// <summary>A list is written by hand: a slip in it is told before anything is drawn, or by the first drawing at the latest.</summary>
    [Theory]
    [InlineData("""[]""", 1024, null)]
    [InlineData("""[{ "name": "lemon", "prompt": "a lemon" }, { "name": "Lemon.png", "prompt": "a lime" }]""", 1024, null)]
    [InlineData("""[{ "name": "../lemon", "prompt": "a lemon" }]""", 1024, null)]
    [InlineData("""[{ "name": "/tmp/lemon", "prompt": "a lemon" }]""", 1024, null)]
    [InlineData("""[{ "prompt": "a lemon" }]""", 1024, null)]
    [InlineData("""[{ "name": "lemon" }]""", 1024, null)]
    [InlineData("""[{ "name": "lemon", "prompt": "a lemon" }, { "name": "pear", "prompt": "a pear", "count": 9 }]""", 1024, null)]
    [InlineData("""[{ "name": "lemon", "prompt": "a lemon" }, { "name": "pear", "prompt": "a pear", "count": 3, "seeds": [1, 2] }]""", 1024, null)]
    [InlineData("""[{ "name": "lemon", "prompt": "a lemon" }]""", 1000, null)]
    [InlineData("""[{ "name": "lemon", "prompt": "a lemon" }]""", 1024, "birefnet")]
    public async Task GenerateMany_OfWhatCannotBe_IsRefusedForIt(string drawings, int width, string? model)
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string folder = Path.Combine(imagery.Pictures, "undrawn");

        CallToolResult refused = await client.CallToolAsync(
            "imagery_generate_batch",
            new Dictionary<string, object?> { ["drawings"] = JsonNode.Parse(drawings), ["folder"] = folder, ["width"] = width, ["model"] = model });

        Assert.Equal("arguments", refused.Type());
        Assert.False(File.Exists(Path.Combine(folder, "lemon.png")));
    }

    [Fact]
    public async Task RemoveBackgrounds_OfAFolder_SavesEachInItsPlaceAndNamesTheOneThatFailed()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string lemon = imagery.WriteScene("cut/lemon.png");
        string below = imagery.WriteScene("cut/below/lemon.png");
        string broken = imagery.WriteText("cut/broken.jpg");
        imagery.WriteText("cut/notes.txt");
        string folder = Path.Combine(imagery.Pictures, "cut");

        CallToolResult answer = await client.CallToolAsync("imagery_remove_background_batch", Asking(Path.GetDirectoryName(lemon)!, folder, ("withMask", true)));
        JsonNode result = answer.Data()!["result"]!;

        Assert.True(answer.IsOk(), answer.Text());
        Assert.StartsWith("job://imagery/cutout/", answer.Report()!.Uri, StringComparison.Ordinal);
        Assert.Equal((2, 0, 1), CountsOf(result));
        Assert.Equal([(below, Path.Combine(folder, "below", "lemon.png")), (lemon, Path.Combine(folder, "lemon.png"))], ResultsOf(result));
        Assert.Equal((broken, "arguments"), (result["failed"]![0]!["name"]!.GetValue<string>(), result["failed"]![0]!["type"]!.GetValue<string>()));
        Assert.All(result["done"]!.AsArray(), picture => Assert.True(File.Exists(picture!["mask"]!.GetValue<string>())));
        Assert.Equal(2, result["shown"]!.AsArray().Count);
        Assert.Equal(2, answer.Content.OfType<ImageContentBlock>().Count());
    }

    /// <summary>The results lie below the pictures, so a second call must neither do the first one's work again nor cut out of its results.</summary>
    [Fact]
    public async Task RemoveBackgrounds_AskedForAgain_DoesOnlyWhatIsNewOrChangedOrGone()
    {
        string source = Path.GetDirectoryName(imagery.WriteScene("recut/one.png"))!;
        imagery.WriteScene("recut/two.png");
        string folder = Path.Combine(source, "cut");

        (int, int, int) first = await CutAsync(source, folder);
        (int, int, int) again = await CutAsync(source, folder);
        imagery.WriteScene("recut/three.png");
        imagery.WriteNight("recut/two.png");
        (int, int, int) changed = await CutAsync(source, folder);
        File.Delete(Path.Combine(folder, "one.png"));
        (int, int, int) gone = await CutAsync(source, folder);

        Assert.Equal([(2, 0, 0), (0, 2, 0), (2, 1, 0), (1, 2, 0)], [first, again, changed, gone]);
    }

    /// <summary>The same picture at another scale is other work, and the first result may be the one somebody chose.</summary>
    [Fact]
    public async Task EnlargeMany_AtAnotherScale_MakesThemAnewBesideTheFirst()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string picture = imagery.WriteScene("scaled/lemon.png");
        string folder = Path.Combine(imagery.Pictures, "scaled");

        CallToolResult twice = await client.CallToolAsync("imagery_enlarge_batch", Asking(picture, folder));
        CallToolResult thrice = await client.CallToolAsync("imagery_enlarge_batch", Asking(picture, folder, ("scale", 3)));

        Assert.StartsWith("job://imagery/enlarge/", twice.Report()!.Uri, StringComparison.Ordinal);
        Assert.Equal([(picture, Path.Combine(folder, "lemon.png"))], ResultsOf(twice.Data()!["result"]!));
        Assert.Equal([(picture, Path.Combine(folder, "lemon-2.png"))], ResultsOf(thrice.Data()!["result"]!));
    }

    [Theory]
    [InlineData("folder", "cut")]
    [InlineData("folder", "/dev/null/cut")]
    [InlineData("pictures", new[] { "/tmp/there-is-none" })]
    [InlineData("pictures", new string[0])]
    [InlineData("scale", EnlargementLimits.MaxScale + 1)]
    [InlineData("model", "birefnet")]
    [InlineData("wait", -1)]
    public async Task EnlargeMany_WithAnArgumentThatCannotBe_IsRefusedForIt(string name, object value)
    {
        await using McpClient client = await imagery.ConnectedAsync();

        CallToolResult refused = await client.CallToolAsync("imagery_enlarge_batch", Asking(imagery.WriteScene("refused/lemon.png"), Path.Combine(imagery.Pictures, "never"), (name, value)));

        Assert.Equal("arguments", refused.Type());
    }

    [Fact]
    public async Task RemoveBackgrounds_IntoTheFolderOfThePictures_IsRefused()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string source = Path.GetDirectoryName(imagery.WriteScene("same/lemon.png"))!;

        CallToolResult refused = await client.CallToolAsync("imagery_remove_background_batch", Asking(source, $"{source}{Path.DirectorySeparatorChar}"));

        Assert.Equal("arguments", refused.Type());
        Assert.Single(Directory.GetFiles(source));
    }

    /// <summary>Masks nobody asks for any more may be gone: what was cut out is still there, and is not cut again.</summary>
    [Fact]
    public async Task RemoveBackgrounds_AgainWithoutTheMasksThatWereDeleted_PassesOverWhatIsDone()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string source = Path.GetDirectoryName(imagery.WriteScene("unmasked/lemon.png"))!;
        string folder = Path.Combine(imagery.Pictures, "unmasked-cut");
        await client.CallToolAsync("imagery_remove_background_batch", Asking(source, folder, ("withMask", true)));

        File.Delete(Path.Combine(folder, "lemon-mask.png"));
        CallToolResult again = await client.CallToolAsync("imagery_remove_background_batch", Asking(source, folder));

        Assert.Equal((0, 1, 0), CountsOf(again.Data()!["result"]!));
        Assert.Null(again.Data()!["result"]!["done"]![0]!["mask"]);
    }

    /// <summary>The results go above the pictures: none of the pictures lies in it, so none is taken for a result.</summary>
    [Fact]
    public async Task RemoveBackgrounds_IntoTheFolderAboveThePictures_SavesEachThere()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string lemon = imagery.WriteScene("above/raw/lemon.png");
        string source = Path.GetDirectoryName(lemon)!;
        string folder = Path.GetDirectoryName(source)!;

        CallToolResult answer = await client.CallToolAsync("imagery_remove_background_batch", Asking(source, folder));

        Assert.Equal([(lemon, Path.Combine(folder, "lemon.png"))], ResultsOf(answer.Data()!["result"]!));
    }

    [Fact]
    public async Task RemoveBackgrounds_OfAFileIntoItsOwnFolder_IsRefused()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string lemon = imagery.WriteScene("own/lemon.png");

        CallToolResult refused = await client.CallToolAsync("imagery_remove_background_batch", Asking(lemon, Path.GetDirectoryName(lemon)!));

        Assert.Equal("arguments", refused.Type());
    }

    private async Task<(int Made, int Skipped, int Failed)> CutAsync(string source, string folder)
    {
        await using McpClient client = await imagery.ConnectedAsync();
        CallToolResult answer = await client.CallToolAsync("imagery_remove_background_batch", Asking(source, folder));

        return CountsOf(answer.Data()!["result"]!);
    }

    private static (int Made, int Skipped, int Failed) CountsOf(JsonNode result) =>
        (result["made"]!.GetValue<int>(), result["skipped"]!.GetValue<int>(), result["failedInAll"]!.GetValue<int>());

    private static IEnumerable<(string, string)> ResultsOf(JsonNode result) =>
        result["done"]!.AsArray().Select(picture => (picture!["picture"]!.GetValue<string>(), picture["file"]!.GetValue<string>()));

    private static string Said(JsonElement parameters, string name) => parameters.GetProperty(name).GetProperty("description").GetString()!;

    private static Dictionary<string, object?> Asking(string pictures, string folder, params (string Name, object Value)[] others)
    {
        Dictionary<string, object?> arguments = new() { ["pictures"] = new[] { pictures }, ["folder"] = folder };

        foreach ((string name, object value) in others)
            arguments[name] = value;

        return arguments;
    }
}
