using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Sdk.Mcp.JobClient;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.MCP.Imagery.Tests;

/// <summary>The server as a program, started the way a client starts it: the build beside the tests, or the one SNAIL_IMAGERY_SERVER names.</summary>
[Collection(ImageryCollection.Name)]
public sealed class StdioContractTests(ImageryServerProgram imagery)
{
    private const string Assembly = "Snail.MCP.Imagery";

    [Fact]
    public async Task Tools_AsListed_KeepTheGuardRules()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        IList<McpClientTool> listed = await client.ListToolsAsync();

        Assert.Empty(ToolGuards.Problems(listed.Select(tool => tool.ProtocolTool)));
        Assert.Equal(
            [
                "imagery_cancel", "imagery_diagnose", "imagery_edit", "imagery_embed", "imagery_enlarge", "imagery_enlarge_batch", "imagery_generate", "imagery_generate_batch", "imagery_history",
                "imagery_model_add", "imagery_model_install", "imagery_model_remove", "imagery_models", "imagery_remove_background", "imagery_remove_background_batch", "imagery_search"
            ],
            listed.Select(tool => tool.Name).Order(StringComparer.Ordinal));
    }

    /// <summary>A client knows the server by the command a person types to start it.</summary>
    [Fact]
    public async Task Initialize_AsAProgram_NamesTheServerByItsCommand()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        Assert.Equal("s3l-mcp-imagery", client.ServerInfo?.Name);
    }

    /// <summary>A limit written in a description drifts from the one the Imagery server holds; the words are held to the library.</summary>
    [Fact]
    public async Task Generate_AsListed_NamesTheLimitsOfTheLibrary()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        IList<McpClientTool> listed = await client.ListToolsAsync();
        JsonElement parameters = listed.Single(tool => tool.Name == "imagery_generate").ProtocolTool.InputSchema.GetProperty("properties");
        string side = $"a multiple of {DrawingLimits.SideStep} from {DrawingLimits.MinSide} to {DrawingLimits.MaxSide}; {DrawingLimits.DefaultSide} when not given";

        Assert.Contains($"up to {DrawingLimits.MaxPromptLength} characters", Said(parameters, "prompt"), StringComparison.Ordinal);
        Assert.Contains(side, Said(parameters, "width"), StringComparison.Ordinal);
        Assert.Contains(side, Said(parameters, "height"), StringComparison.Ordinal);
        Assert.Contains($"1 to {DrawingLimits.MaxSeeds}", Said(parameters, "count"), StringComparison.Ordinal);
        Assert.Contains($"up to {DrawingLimits.MaxSeeds}", Said(parameters, "seeds"), StringComparison.Ordinal);
        Assert.Contains($"1 to {DrawingLimits.MaxSteps}", Said(parameters, "steps"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RemoveBackground_AsListed_NamesTheLimitsOfTheLibrary()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        IList<McpClientTool> listed = await client.ListToolsAsync();
        JsonElement parameters = listed.Single(tool => tool.Name == "imagery_remove_background").ProtocolTool.InputSchema.GetProperty("properties");

        Assert.Contains($"up to {ImageryLimits.MaxPictureBytes / 1_000_000} MB and {ImageryLimits.MaxPicturePixels / 1_000_000} megapixels", Said(parameters, "picture"), StringComparison.Ordinal);
        Assert.Contains($"up to {CutoutLimits.MaxBoxes},", Said(parameters, "boxes"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Diagnose_WithNoServerSet_SaysWhatToSet()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        CallToolResult answer = await client.CallToolAsync("imagery_diagnose", new Dictionary<string, object?>());

        Assert.True(answer.IsOk(), answer.Text());
        Assert.Equal(Assembly, answer.Data()!["server"]!.GetValue<string>());
        Assert.Contains("SNAIL_MCP_IMAGERY_ADDRESS", answer.Data()!["problem"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("imagery_models")]
    [InlineData("imagery_generate")]
    [InlineData("imagery_edit")]
    [InlineData("imagery_remove_background")]
    [InlineData("imagery_enlarge")]
    [InlineData("imagery_remove_background_batch")]
    [InlineData("imagery_enlarge_batch")]
    [InlineData("imagery_generate_batch")]
    [InlineData("imagery_search")]
    [InlineData("imagery_embed")]
    [InlineData("imagery_model_add")]
    [InlineData("imagery_model_install")]
    [InlineData("imagery_model_remove")]
    public async Task Tool_WithNoServerSet_IsRefusedAsNotConfigured(string tool)
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        CallToolResult refused = await client.CallToolAsync(tool, Asking("a lemon", "/tmp/never.png", ("name", "z-image-turbo"), ("repository", "a/b"), ("picture", "/tmp/none.png"), ("photos", Array.Empty<string>()), ("pictures", Array.Empty<string>()), ("folder", "/tmp/never"), ("drawings", Array.Empty<object>())));

        Assert.Equal("notConfigured", refused.Type());
    }

    [Fact]
    public async Task Diagnose_WithTheServer_SaysHowItIs()
    {
        await using McpClient client = await ConnectedAsync();

        CallToolResult answer = await client.CallToolAsync("imagery_diagnose", new Dictionary<string, object?>());

        Assert.Equal("tests", answer.Data()!["imagery"]!["client"]!.GetValue<string>());
        Assert.Null(answer.Data()!["problem"]);
    }

    [Fact]
    public async Task Diagnose_WithAWrongKey_SaysTheKeyIsWrong()
    {
        await using McpClient client = await ConnectedAsync("wrong");

        CallToolResult answer = await client.CallToolAsync("imagery_diagnose", new Dictionary<string, object?>());

        Assert.Contains("key", answer.Data()!["problem"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Models_WithAWrongKey_IsRefusedAsUnauthorized()
    {
        await using McpClient client = await ConnectedAsync("wrong");

        CallToolResult refused = await client.CallToolAsync("imagery_models", new Dictionary<string, object?>());

        Assert.Equal("unauthorized", refused.Type());
    }

    [Fact]
    public async Task Models_OfTheServer_AreListed()
    {
        await using McpClient client = await ConnectedAsync();

        CallToolResult answer = await client.CallToolAsync("imagery_models", new Dictionary<string, object?>());

        Assert.True(answer.Data()!["models"]![0]!["isInstalled"]!.GetValue<bool>(), answer.Text());
    }

    [Fact]
    public async Task Generate_Two_SavesTwoFilesAndShowsThem()
    {
        await using McpClient client = await ConnectedAsync();
        string file = Path.Combine(imagery.Pictures, "two", "lemon.png");

        CallToolResult answer = await client.CallToolAsync("imagery_generate", Asking("a lemon", file, ("seeds", new[] { 5, 9 })));

        Assert.True(answer.IsOk(), answer.Text());
        Assert.Equal([file, file.Replace(".png", "-2.png", StringComparison.Ordinal)], answer.Data()!["result"]!["pictures"]!.AsArray().Select(picture => picture!["file"]!.GetValue<string>()));
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(file)!).Length);
        Assert.Equal(["image/jpeg", "image/jpeg"], answer.Content.OfType<ImageContentBlock>().Select(image => image.MimeType));
    }

    /// <summary>The picture that is there may be the one somebody chose.</summary>
    [Fact]
    public async Task Generate_OverAFileThatIsThere_LeavesItAlone()
    {
        await using McpClient client = await ConnectedAsync();
        string file = Path.Combine(Directory.CreateDirectory(Path.Combine(imagery.Pictures, "kept")).FullName, "lemon.png");
        await File.WriteAllTextAsync(file, "chosen");

        JobReport report = await client.CallJobAsync("imagery_generate", Asking("a lemon", file));

        Assert.Equal(JobState.Succeeded, report.State);
        Assert.Equal("chosen", await File.ReadAllTextAsync(file));
        Assert.EndsWith("lemon-2.png", report.Result!.Value.GetProperty("pictures")[0].GetProperty("file").GetString(), StringComparison.Ordinal);
    }

    /// <summary>A client that cannot wait is answered with the running job, which its resource follows.</summary>
    [Fact]
    public async Task Generate_AskedWithNoWait_AnswersWithTheRunningJob()
    {
        await using McpClient client = await ConnectedAsync();

        CallToolResult started = await client.CallToolAsync("imagery_generate", Asking("slow", Path.Combine(imagery.Pictures, "slow.png"), ("wait", 0)));
        JobReport read = await client.ReadJobAsync(started.Report()!.Uri);

        Assert.StartsWith("job://imagery/generate/", started.Report()!.Uri, StringComparison.Ordinal);
        Assert.Equal(JobState.Running, read.State);
    }

    [Fact]
    public async Task Generate_WhenMfluxFails_SaysWhy()
    {
        await using McpClient client = await ConnectedAsync();

        CallToolResult failed = await client.CallToolAsync("imagery_generate", Asking("fail", Path.Combine(imagery.Pictures, "fail.png")));

        Assert.Equal("engine", failed.Type());
        Assert.Contains("out of memory", failed.Text(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("file", "lemon.png")]
    [InlineData("file", "/tmp/lemon.jpg")]
    [InlineData("count", 9)]
    [InlineData("wait", -1)]
    [InlineData("width", 1000)]
    [InlineData("urgency", "now")]
    public async Task Generate_WithAnArgumentThatCannotBe_IsRefusedForIt(string name, object value)
    {
        await using McpClient client = await ConnectedAsync();

        CallToolResult refused = await client.CallToolAsync("imagery_generate", Asking("a lemon", Path.Combine(imagery.Pictures, "never.png"), (name, value)));

        Assert.Equal("arguments", refused.Type());
    }

    [Fact]
    public async Task RemoveBackground_OfAPicture_SavesTheSubjectAndItsMaskAndShowsIt()
    {
        await using McpClient client = await ConnectedAsync();
        string picture = imagery.WriteScene("subject.png");
        string file = Path.Combine(imagery.Pictures, "subject", "thing.png");

        CallToolResult answer = await client.CallToolAsync("imagery_remove_background", Cutting(picture, file, ("withMask", true)));
        JsonNode? cutout = answer.Data()?["result"]?["cutouts"]?[0];

        Assert.True(answer.IsOk(), answer.Text());
        Assert.Equal((file, file.Replace(".png", "-mask.png", StringComparison.Ordinal)), (cutout!["file"]!.GetValue<string>(), cutout["mask"]!.GetValue<string>()));
        Assert.Null(cutout["box"]);
        Assert.Equal(0.2, cutout["coverage"]!.GetValue<double>(), 0.02);
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(file)!).Length);
        Assert.Equal("image/jpeg", Assert.Single(answer.Content.OfType<ImageContentBlock>()).MimeType);
    }

    [Fact]
    public async Task RemoveBackground_ByBoxes_SavesEachThingAndNamesTheEmptyBoxes()
    {
        await using McpClient client = await ConnectedAsync();
        string file = Path.Combine(imagery.Pictures, "boxes", "thing.png");
        Box[] boxes = [new(0.58, 0.36, 0.92, 0.84), new(0.4, 0.8, 0.5, 0.95), new(0.09, 0.18, 0.31, 0.62)];

        JobReport report = await client.CallJobAsync("imagery_remove_background", Cutting(imagery.WriteScene("boxes.png"), file, ("boxes", boxes.Select(Edges))));
        JsonElement result = report.Result!.Value;

        Assert.Equal([1, 3], result.GetProperty("cutouts").EnumerateArray().Select(cutout => cutout.GetProperty("box").GetInt32()));
        Assert.Equal([2], result.GetProperty("emptyBoxes").EnumerateArray().Select(box => box.GetInt32()));
        Assert.EndsWith("thing-2.png", result.GetProperty("cutouts")[1].GetProperty("file").GetString(), StringComparison.Ordinal);
        Assert.StartsWith("job://imagery/cutout/", report.Uri, StringComparison.Ordinal);
    }

    /// <summary>A caller that goes on to use the file must not take an empty answer for a success.</summary>
    [Fact]
    public async Task RemoveBackground_WithNothingInTheBox_SaysSo()
    {
        await using McpClient client = await ConnectedAsync();
        string file = Path.Combine(imagery.Pictures, "nothing", "thing.png");

        CallToolResult failed = await client.CallToolAsync(
            "imagery_remove_background",
            Cutting(imagery.WriteScene("nothing.png"), file, ("boxes", new[] { Edges(new Box(0.4, 0.8, 0.5, 0.95)) })));

        Assert.Equal("nothingFound", failed.Type());
        Assert.False(File.Exists(file));
    }

    [Theory]
    [InlineData("picture", "scene.png")]
    [InlineData("picture", "/tmp/there-is-none.png")]
    [InlineData("file", "/tmp/thing.jpg")]
    [InlineData("wait", -1)]
    [InlineData("model", "flux2-klein-4b")]
    public async Task RemoveBackground_WithAnArgumentThatCannotBe_IsRefusedForIt(string name, object value)
    {
        await using McpClient client = await ConnectedAsync();
        string file = Path.Combine(imagery.Pictures, "refused.png");

        CallToolResult refused = await client.CallToolAsync("imagery_remove_background", Cutting(imagery.WriteScene("refused.png"), file, (name, value)));

        Assert.Equal("arguments", refused.Type());
    }

    /// <summary>The whole life of a model: it comes, it is there, it goes; nothing else in the class needs it.</summary>
    [Fact]
    public async Task Model_InstalledAndRemoved_ComesAndGoes()
    {
        await using McpClient client = await ConnectedAsync();

        JobReport installed = await client.CallJobAsync("imagery_model_install", Naming("z-image-turbo"));
        bool isThere = await IsInstalledAsync(client, "z-image-turbo");
        CallToolResult removed = await client.CallToolAsync("imagery_model_remove", Naming("z-image-turbo"));

        Assert.Equal(JobState.Succeeded, installed.State);
        Assert.StartsWith("job://imagery/install/", installed.Uri, StringComparison.Ordinal);
        Assert.True(isThere);
        Assert.Equal("z-image-turbo", removed.Data()!["name"]!.GetValue<string>());
        Assert.False(await IsInstalledAsync(client, "z-image-turbo"));
    }

    [Fact]
    public async Task RemoveModel_OthersUse_IsRefusedWithTheirNames()
    {
        await using McpClient client = await ConnectedAsync();

        CallToolResult refused = await client.CallToolAsync("imagery_model_remove", Naming("flux2-klein-4b"));

        Assert.Equal("inUse", refused.Type());
        Assert.Contains("Cookbook", refused.Text(), StringComparison.Ordinal);
        Assert.True(await IsInstalledAsync(client, "flux2-klein-4b"));
    }

    [Theory]
    [InlineData("imagery_model_install", "sdxl", "notFound")]
    [InlineData("imagery_model_remove", "sdxl", "notFound")]
    [InlineData("imagery_model_install", " ", "arguments")]
    [InlineData("imagery_model_remove", "", "arguments")]
    public async Task ModelTool_WithANameThatIsNone_IsRefusedForIt(string tool, string name, string type)
    {
        await using McpClient client = await ConnectedAsync();

        Assert.Equal(type, (await client.CallToolAsync(tool, Naming(name))).Type());
    }

    [Theory]
    [InlineData("imagery_model_install")]
    [InlineData("imagery_model_remove")]
    public async Task ModelTool_WithAKeyThatMayOnlyDraw_IsForbidden(string tool)
    {
        await using McpClient client = await ConnectedAsync(ImageryServerProgram.DrawingKey);

        Assert.Equal("forbidden", (await client.CallToolAsync(tool, Naming("z-image-turbo"))).Type());
    }

    private static Dictionary<string, object?> Cutting(string picture, string file, params (string Name, object Value)[] others)
    {
        Dictionary<string, object?> arguments = new() { ["picture"] = picture, ["file"] = file };

        foreach ((string name, object value) in others)
            arguments[name] = value;

        return arguments;
    }

    private static Dictionary<string, double> Edges(Box box) =>
        new() { ["left"] = box.Left, ["top"] = box.Top, ["right"] = box.Right, ["bottom"] = box.Bottom };

    private static Dictionary<string, object?> Naming(string model) => new() { ["name"] = model };

    private static async Task<bool> IsInstalledAsync(McpClient client, string name)
    {
        CallToolResult answer = await client.CallToolAsync("imagery_models", new Dictionary<string, object?>());

        return answer.Data()!["models"]!.AsArray().Single(model => model!["name"]!.GetValue<string>() == name)!["isInstalled"]!.GetValue<bool>();
    }

    private static string Said(JsonElement parameters, string name) => parameters.GetProperty(name).GetProperty("description").GetString()!;

    private static Dictionary<string, object?> Asking(string prompt, string file, params (string Name, object Value)[] others)
    {
        Dictionary<string, object?> arguments = new() { ["prompt"] = prompt, ["file"] = file };

        foreach ((string name, object value) in others)
            arguments[name] = value;

        return arguments;
    }

    private Task<McpClient> ConnectedAsync(string key = ImageryServerProgram.Key) => imagery.ConnectedAsync(key);
}
