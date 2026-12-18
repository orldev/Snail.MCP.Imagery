using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Snail.MCP.Imagery.Adapters.History;
using Snail.MCP.Imagery.Application.History;
using Snail.Sdk.Mcp.Testing;

namespace Snail.MCP.Imagery.Tests;

/// <summary>Asking how earlier pictures were made and putting models on the list, over the whole way to the Imagery server and back.</summary>
[Collection(ImageryCollection.Name)]
public sealed class HistoryContractTests(ImageryServerProgram imagery)
{
    [Fact]
    public async Task History_AsListed_NamesItsLimits()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        Tool tool = (await client.ListToolsAsync()).Single(listed => listed.Name == "imagery_history").ProtocolTool;
        JsonElement parameters = tool.InputSchema.GetProperty("properties");

        Assert.Contains($"the newest {HistoryStore.MaxKept} works", tool.Description!.ReplaceLineEndings(" "), StringComparison.Ordinal);
        Assert.Contains($"1 to {HistoryParameters.MaxFound}; {HistoryParameters.DefaultFound} when not given", Said(parameters, "most"), StringComparison.Ordinal);
    }

    /// <summary>The second of two pictures, moved and renamed: its own seed comes back and not the other one.</summary>
    [Fact]
    public async Task History_OfAFile_SaysWhatThatPictureWasMadeOf()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string[] files = await DrawAsync(client, "a quince in the rain", 5, 9);
        string moved = Path.Combine(imagery.Pictures, "moved-quince.png");
        File.Move(files[1], moved);

        JsonNode drawing = Assert.Single(await FoundAsync(client, ("file", moved)))!;
        JsonNode picture = Assert.Single(drawing["pictures"]!.AsArray())!;

        Assert.Equal(("a quince in the rain", "flux2-klein-4b", 0), (Text(drawing, "prompt"), Text(drawing, "model"), drawing["photos"]!.GetValue<int>()));
        Assert.Equal((2, 9), (picture["number"]!.GetValue<int>(), picture["seed"]!.GetValue<int>()));
    }

    [Fact]
    public async Task History_ByItsWordsInAnotherOrderAndCase_FindsTheDrawing()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        await DrawAsync(client, "Гранат на подоконнике", 3);

        Assert.Single(await FoundAsync(client, ("words", "подоконнике ГРАНАТ"), ("since", Day(today.AddDays(-1))), ("until", Day(today.AddDays(1)))));
    }

    /// <summary>The first and the last day there are have no midnight that can be written down everywhere: they still bound a search.</summary>
    [Fact]
    public async Task History_FromTheFirstDayToTheLast_FindsTheDrawing()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        await DrawAsync(client, "Айва на полке", 3);

        Assert.Single(await FoundAsync(client, ("words", "айва"), ("since", "0001-01-01"), ("until", "9999-12-31")));
    }

    [Theory]
    [InlineData("until", -2)]
    [InlineData("since", 2)]
    public async Task History_ByDaysThatLeaveTheDrawingOut_FindsNothing(string bound, int days)
    {
        await using McpClient client = await imagery.ConnectedAsync();
        await DrawAsync(client, "Хурма на блюде", 3);

        Assert.Empty(await FoundAsync(client, ("words", "хурма"), (bound, Day(DateOnly.FromDateTime(DateTime.Now).AddDays(days)))));
    }

    [Fact]
    public async Task History_WithMostOne_AnswersWithOne()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        await DrawAsync(client, "a fig and a plum", 3, 4);

        Assert.Single(await FoundAsync(client, ("most", 1)));
    }

    /// <summary>The history lies on this machine: the server behind may be off, or be none at all.</summary>
    [Fact]
    public async Task History_WithoutAServer_RemembersWhatAnEarlierProgramDrew()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string[] files = await DrawAsync(client, "a medlar in the snow", 4);

        await using McpClient another = await ImageryServerProgram.UnconnectedAsync();

        Assert.Single(await FoundAsync(another, ("words", "medlar")));
        Assert.Single(await FoundAsync(another, ("file", files[0])));
    }

    [Fact]
    public async Task History_OfAnEditing_NamesThePhotosAndTheFile()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string photo = imagery.WriteScene("before.png");
        string file = await DoneAsync(client, "imagery_edit", "persimmon", ("prompt", "a persimmon instead"), ("photos", new[] { photo }));

        JsonNode work = Assert.Single(await FoundAsync(client, ("file", file)))!;

        Assert.Equal(("editing", "a persimmon instead"), (Text(work, "kind"), Text(work, "prompt")));
        Assert.Equal([photo], Texts(work, "sources"));
        Assert.Equal(file, Text(Assert.Single(work["files"]!.AsArray())!, "file"));
    }

    [Fact]
    public async Task History_OfACutout_NamesItsBoxesThePictureAndTheMask()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string scene = imagery.WriteScene("loquat-scene.png");
        object[] boxes = [new { left = 0.05, top = 0.1, right = 0.35, bottom = 0.7 }];
        string file = await DoneAsync(client, "imagery_remove_background", "loquat", ("picture", scene), ("boxes", boxes), ("withMask", true));

        JsonNode work = Assert.Single(await FoundAsync(client, ("words", "loquat"), ("kind", "cutout")))!;

        Assert.Equal(0.35, Assert.Single(work["boxes"]!.AsArray())!["right"]!.GetValue<double>());
        Assert.Equal([scene], Texts(work, "sources"));
        Assert.Equal([file, file.Replace(".png", "-mask.png", StringComparison.Ordinal)], work["files"]!.AsArray().Select(saved => Text(saved!, "file")));
        Assert.Null(work["prompt"]);
    }

    /// <summary>Drawn, cut out, enlarged: the last file leads back to the words, though every file was renamed on the way.</summary>
    [Fact]
    public async Task History_OfAFileMadeInSteps_LeadsBackToTheFirst()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string drawn = Renamed((await DrawAsync(client, "a tangerine on a step", 8))[0]);
        string larger = Renamed(await DoneAsync(client, "imagery_enlarge", "tangerine", ("picture", drawn), ("scale", 2)));
        string edited = Renamed(await DoneAsync(client, "imagery_edit", "tangerine", ("prompt", "peeled"), ("photos", new[] { imagery.WriteNight("table.png"), larger })));

        JsonArray works = await FoundAsync(client, ("file", edited));

        Assert.Equal(["editing", "enlargement", "drawing"], works.Select(work => Text(work!, "kind")));
        Assert.Equal(2, works[1]!["scale"]!.GetValue<int>());
        Assert.Equal("a tangerine on a step", Text(works[2]!, "prompt"));
    }

    [Fact]
    public async Task History_OfAPictureThatSaysNothing_IsNotFound()
    {
        await using McpClient client = await imagery.ConnectedAsync();

        Assert.Equal("notFound", (await client.CallToolAsync("imagery_history", Asking(("file", imagery.WriteScene("unmarked.png"))))).Type());
        Assert.Equal("notFound", (await client.CallToolAsync("imagery_history", Asking(("file", imagery.WriteText("unmarked.txt"))))).Type());
    }

    [Theory]
    [InlineData("file", "lemon.png")]
    [InlineData("file", "/tmp/there-is-none.png")]
    [InlineData("kind", "painting")]
    [InlineData("since", "yesterday")]
    [InlineData("most", 0)]
    [InlineData("most", HistoryParameters.MaxFound + 1)]
    public async Task History_WithAnArgumentThatCannotBe_IsRefusedForIt(string name, object value)
    {
        await using McpClient client = await imagery.ConnectedAsync();

        Assert.Equal("arguments", (await client.CallToolAsync("imagery_history", Asking((name, value)))).Type());
    }

    [Fact]
    public async Task History_WithAFileAndWords_IsRefused()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string picture = imagery.WriteScene("both.png");

        Assert.Equal("arguments", (await client.CallToolAsync("imagery_history", Asking(("file", picture), ("words", "a lemon")))).Type());
    }

    [Fact]
    public async Task Models_OfTheServer_NameTheWeightsOfNone()
    {
        await using McpClient client = await imagery.ConnectedAsync();

        JsonNode listed = (await client.CallToolAsync("imagery_models", Asking())).Data()!;
        JsonNode stranger = Assert.Single(listed["unlisted"]!.AsArray())!;

        Assert.Equal(("somebody/elses", ImageryServerProgram.UnlistedBytes), (Text(stranger, "repository"), stranger["bytes"]!.GetValue<long>()));
        Assert.Equal(0, listed["unusedBytes"]!.GetValue<long>());
    }

    [Fact]
    public async Task AddModel_ThatIsOnTheList_AnswersWithIt()
    {
        await using McpClient client = await imagery.ConnectedAsync();

        CallToolResult answer = await client.CallToolAsync("imagery_model_add", Asking(("repository", "tongyi-mai/z-image-turbo"), ("purpose", "drawing")));

        Assert.True(answer.IsOk(), answer.Text());
        Assert.Equal("z-image-turbo", Text(answer.Data()!, "name"));
    }

    [Theory]
    [InlineData("repository", "z-image-turbo", "arguments")]
    [InlineData("repository", "../etc/passwd", "arguments")]
    [InlineData("purpose", "painting", "arguments")]
    [InlineData("purpose", "boxes", "arguments")]
    [InlineData("purpose", "editing", "conflict")]
    public async Task AddModel_WithAnArgumentThatCannotBe_IsRefusedForIt(string name, string value, string type)
    {
        await using McpClient client = await imagery.ConnectedAsync();

        Assert.Equal(type, (await client.CallToolAsync("imagery_model_add", Asking(("repository", "Tongyi-MAI/Z-Image-Turbo"), (name, value)))).Type());
    }

    [Fact]
    public async Task AddModel_WithAKeyThatMayOnlyDraw_IsForbidden()
    {
        await using McpClient guest = await imagery.ConnectedAsync(ImageryServerProgram.DrawingKey);

        Assert.Equal("forbidden", (await guest.CallToolAsync("imagery_model_add", Asking(("repository", "a/b")))).Type());
    }

    private async Task<string[]> DrawAsync(McpClient client, string prompt, params int[] seeds)
    {
        string file = Path.Combine(imagery.Pictures, "history", $"{Guid.NewGuid():N}.png");
        CallToolResult answer = await client.CallToolAsync("imagery_generate", Asking(("prompt", prompt), ("file", file), ("seeds", seeds)));

        Assert.True(answer.IsOk(), answer.Text());

        return [.. answer.Data()!["result"]!["pictures"]!.AsArray().Select(picture => Text(picture!, "file"))];
    }

    /// <summary>The first file a tool saved its work as.</summary>
    private async Task<string> DoneAsync(McpClient client, string tool, string name, params (string Name, object Value)[] arguments)
    {
        string file = Path.Combine(imagery.Pictures, "history", $"{name}-{Guid.NewGuid():N}.png");
        CallToolResult answer = await client.CallToolAsync(tool, Asking([.. arguments, ("file", file)]));

        Assert.True(answer.IsOk(), answer.Text());

        return file;
    }

    private static string Renamed(string file)
    {
        string moved = Path.Combine(Path.GetDirectoryName(file)!, $"renamed-{Guid.NewGuid():N}.png");
        File.Move(file, moved);

        return moved;
    }

    private static async Task<JsonArray> FoundAsync(McpClient client, params (string Name, object Value)[] search)
    {
        CallToolResult answer = await client.CallToolAsync("imagery_history", Asking(search));

        Assert.True(answer.IsOk(), answer.Text());

        return answer.Data()!["works"]!.AsArray();
    }

    private static Dictionary<string, object?> Asking(params (string Name, object Value)[] arguments)
    {
        Dictionary<string, object?> asked = [];

        foreach ((string name, object value) in arguments)
            asked[name] = value;

        return asked;
    }

    private static string Day(DateOnly day) => day.ToString("O", CultureInfo.InvariantCulture);

    private static string Text(JsonNode node, string name) => node[name]!.GetValue<string>();

    private static IEnumerable<string> Texts(JsonNode node, string name) => node[name]!.AsArray().Select(value => value!.GetValue<string>());

    private static string Said(JsonElement parameters, string name) => parameters.GetProperty(name).GetProperty("description").GetString()!;
}
