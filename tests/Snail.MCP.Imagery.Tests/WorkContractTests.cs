using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Sdk.Mcp.JobClient;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.MCP.Imagery.Tests;

/// <summary>Drawing from photos, making pictures larger and stopping a job, over the whole way to the Imagery server and back.</summary>
[Collection(ImageryCollection.Name)]
public sealed class WorkContractTests(ImageryServerProgram imagery)
{
    [Fact]
    public async Task Edit_AsListed_NamesTheLimitsOfTheLibrary()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        JsonElement parameters = await ParametersOfAsync(client, "imagery_edit");
        string side = $"a multiple of {DrawingLimits.SideStep} from {DrawingLimits.MinSide} to {DrawingLimits.MaxSide}";

        Assert.Contains($"up to {DrawingLimits.MaxPromptLength} characters", Said(parameters, "prompt"), StringComparison.Ordinal);
        Assert.Contains($"1 to {DrawingLimits.MaxPhotos} PNG", Said(parameters, "photos"), StringComparison.Ordinal);
        Assert.Contains($"up to {ImageryLimits.MaxPictureBytes / 1_000_000} MB and {ImageryLimits.MaxPicturePixels / 1_000_000} megapixels", Said(parameters, "photos"), StringComparison.Ordinal);
        Assert.Contains(side, Said(parameters, "width"), StringComparison.Ordinal);
        Assert.Contains(side, Said(parameters, "height"), StringComparison.Ordinal);
        Assert.Contains($"up to {DrawingLimits.MaxSeeds}", Said(parameters, "seeds"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Enlarge_AsListed_NamesTheLimitsOfTheLibrary()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        JsonElement parameters = await ParametersOfAsync(client, "imagery_enlarge");

        Assert.Contains($"{EnlargementLimits.MinScale} to {EnlargementLimits.MaxScale}; {EnlargementLimits.MinScale} when not given", Said(parameters, "scale"), StringComparison.Ordinal);
        Assert.Contains($"at most {EnlargementLimits.MaxPixels} pixels", Said(parameters, "scale"), StringComparison.Ordinal);
        Assert.Contains($"up to {ImageryLimits.MaxPictureBytes / 1_000_000} MB", Said(parameters, "picture"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Edit_OfTwoPhotos_SavesThePicture()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string file = Path.Combine(imagery.Pictures, "edited", "car.png");

        CallToolResult answer = await EditTwoAsync(client, file);

        Assert.True(answer.IsOk(), answer.Text());
        Assert.StartsWith("job://imagery/edit/", answer.Report()!.Uri, StringComparison.Ordinal);
        Assert.Equal((file, 7), (answer.Data()!["result"]!["pictures"]![0]!["file"]!.GetValue<string>(), answer.Data()!["result"]!["pictures"]![0]!["seed"]!.GetValue<int>()));
        Assert.Equal("qwen-image-edit-2511", answer.Data()!["result"]!["model"]!.GetValue<string>());
        Assert.True(File.Exists(file));
    }

    [Fact]
    public async Task Edit_OfTwoPhotos_ShowsASmallCopyOfThePicture()
    {
        await using McpClient client = await imagery.ConnectedAsync();

        CallToolResult answer = await EditTwoAsync(client, Path.Combine(imagery.Pictures, "edited", "shown-car.png"));

        Assert.Equal("image/jpeg", Assert.Single(answer.Content.OfType<ImageContentBlock>()).MimeType);
    }

    private async Task<CallToolResult> EditTwoAsync(McpClient client, string file) =>
        await client.CallToolAsync("imagery_edit", Editing([imagery.WriteScene("car.png"), imagery.WriteNight("road.png")], file, ("seeds", new[] { 7 })));

    [Theory]
    [InlineData("photos", 0)]
    [InlineData("photos", DrawingLimits.MaxPhotos + 1)]
    public async Task Edit_WithPhotosThatAreTooManyOrNone_IsRefusedForIt(string name, int count)
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string[] photos = [.. Enumerable.Repeat(imagery.WriteScene("many.png"), count)];

        CallToolResult refused = await client.CallToolAsync("imagery_edit", Editing([], Path.Combine(imagery.Pictures, "never.png"), (name, photos)));

        Assert.Equal("arguments", refused.Type());
        Assert.Contains($"{count} photos", refused.Text(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("photos", new[] { "/tmp/there-is-none.png" })]
    [InlineData("file", "/tmp/car.jpg")]
    [InlineData("width", 1000)]
    [InlineData("model", "flux2-klein-4b")]
    [InlineData("count", 9)]
    public async Task Edit_WithAnArgumentThatCannotBe_IsRefusedForIt(string name, object value)
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string[] photos = [imagery.WriteScene("refused-edit.png")];

        CallToolResult refused = await client.CallToolAsync("imagery_edit", Editing(photos, Path.Combine(imagery.Pictures, "never.png"), (name, value)));

        Assert.Equal("arguments", refused.Type());
    }

    /// <summary>Up to 100,000 characters the server refuses, and past them the client library does before sending: the caller sees one kind of answer.</summary>
    [Theory]
    [InlineData(DrawingLimits.MaxPromptLength + 1)]
    [InlineData(100_001)]
    public async Task Generate_FromTooManyWords_IsRefusedWhoeverNoticesIt(int length)
    {
        await using McpClient client = await imagery.ConnectedAsync();
        Dictionary<string, object?> asked = new() { ["prompt"] = new string('x', length), ["file"] = Path.Combine(imagery.Pictures, "never.png") };

        CallToolResult refused = await client.CallToolAsync("imagery_generate", asked);

        Assert.Equal("arguments", refused.Type());
        Assert.Contains($"{length}", refused.Text(), StringComparison.Ordinal);
    }

    /// <summary>Puts words without end between two drawings that can be drawn: they fail alone.</summary>
    [Fact]
    public async Task GenerateMany_WithTooManyWordsInOne_DrawsTheOthers()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        object[] drawings = [new { name = "first", prompt = "a lemon" }, new { name = "endless", prompt = new string('x', 100_001) }, new { name = "last", prompt = "a lime" }];
        Dictionary<string, object?> asked = new() { ["drawings"] = drawings, ["folder"] = Path.Combine(imagery.Pictures, "endless") };

        CallToolResult answer = await client.CallToolAsync("imagery_generate_batch", asked);

        Assert.True(answer.IsOk(), answer.Text());
        JsonNode result = answer.Data()!["result"]!;
        Assert.Equal(2, result["made"]!.GetValue<int>());
        Assert.Equal(("endless", "arguments"), (result["failed"]![0]!["name"]!.GetValue<string>(), result["failed"]![0]!["type"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Enlarge_OfAPicture_SavesTheLargerOneAndSaysItsSize()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string file = Path.Combine(imagery.Pictures, "larger", "scene.png");

        CallToolResult answer = await client.CallToolAsync("imagery_enlarge", Enlarging(imagery.WriteScene("small.png"), file, ("scale", 3)));

        Assert.True(answer.IsOk(), answer.Text());
        Assert.StartsWith("job://imagery/enlarge/", answer.Report()!.Uri, StringComparison.Ordinal);
        Assert.Equal((3000, 1500), (answer.Data()!["result"]!["width"]!.GetValue<int>(), answer.Data()!["result"]!["height"]!.GetValue<int>()));
        Assert.Equal(file, answer.Data()!["result"]!["file"]!.GetValue<string>());
        Assert.True(File.Exists(file));
        Assert.Equal("image/jpeg", Assert.Single(answer.Content.OfType<ImageContentBlock>()).MimeType);
    }

    [Theory]
    [InlineData("picture", "small.png")]
    [InlineData("file", "/tmp/large.jpg")]
    [InlineData("scale", EnlargementLimits.MaxScale + 1)]
    [InlineData("scale", EnlargementLimits.MinScale - 1)]
    [InlineData("model", "birefnet")]
    [InlineData("wait", -1)]
    public async Task Enlarge_WithAnArgumentThatCannotBe_IsRefusedForIt(string name, object value)
    {
        await using McpClient client = await imagery.ConnectedAsync();

        CallToolResult refused = await client.CallToolAsync("imagery_enlarge", Enlarging(imagery.WriteScene("refused-large.png"), Path.Combine(imagery.Pictures, "never.png"), (name, value)));

        Assert.Equal("arguments", refused.Type());
    }

    /// <summary>Others stand in the same queue: a job nobody wants has to leave the server too, not this program alone.</summary>
    [Fact]
    public async Task Cancel_OfARunningJob_StopsItAtTheServerToo()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        string file = Path.Combine(imagery.Pictures, "unwanted.png");
        CallToolResult started = await client.CallToolAsync("imagery_generate", new Dictionary<string, object?> { ["prompt"] = "endless", ["file"] = file, ["wait"] = 1 });

        CallToolResult stopped = await client.CallToolAsync("imagery_cancel", Job(started.Report()!.Uri));
        using CancellationTokenSource limit = new(TimeSpan.FromSeconds(30));

        while (await IsBusyAsync(client))
            await Task.Delay(100, limit.Token);

        Assert.Equal("cancelled", stopped.Data()!["state"]!.GetValue<string>());
        Assert.Equal(JobState.Cancelled, (await client.ReadJobAsync(started.Report()!.Uri)).State);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public async Task Cancel_OfAJobThatEnded_SaysHowItEnded()
    {
        await using McpClient client = await imagery.ConnectedAsync();
        JobReport ended = await client.CallJobAsync("imagery_enlarge", Enlarging(imagery.WriteScene("ended.png"), Path.Combine(imagery.Pictures, "ended.png")));

        CallToolResult answer = await client.CallToolAsync("imagery_cancel", Job(ended.Uri));

        Assert.Equal("succeeded", answer.Data()!["state"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("job://imagery/generate/none", "notFound")]
    [InlineData("job://imagery/install/none", "arguments")]
    [InlineData("", "notFound")]
    public async Task Cancel_OfWhatIsNoJobToStop_IsRefusedForIt(string job, string type)
    {
        await using McpClient client = await imagery.ConnectedAsync();

        Assert.Equal(type, (await client.CallToolAsync("imagery_cancel", Job(job))).Type());
    }

    private static async Task<bool> IsBusyAsync(McpClient client)
    {
        CallToolResult answer = await client.CallToolAsync("imagery_diagnose", new Dictionary<string, object?>());

        return answer.Data()!["imagery"]!["isBusy"]!.GetValue<bool>();
    }

    private static Dictionary<string, object?> Job(string uri) => new() { ["job"] = uri };

    private static Dictionary<string, object?> Editing(string[] photos, string file, params (string Name, object Value)[] others) =>
        With(new Dictionary<string, object?> { ["prompt"] = "the car on the road", ["photos"] = photos, ["file"] = file }, others);

    private static Dictionary<string, object?> Enlarging(string picture, string file, params (string Name, object Value)[] others) =>
        With(new Dictionary<string, object?> { ["picture"] = picture, ["file"] = file }, others);

    private static Dictionary<string, object?> With(Dictionary<string, object?> arguments, (string Name, object Value)[] others)
    {
        foreach ((string name, object value) in others)
            arguments[name] = value;

        return arguments;
    }

    private static async Task<JsonElement> ParametersOfAsync(McpClient client, string tool) =>
        (await client.ListToolsAsync()).Single(listed => listed.Name == tool).ProtocolTool.InputSchema.GetProperty("properties");

    private static string Said(JsonElement parameters, string name) => parameters.GetProperty(name).GetProperty("description").GetString()!;
}
