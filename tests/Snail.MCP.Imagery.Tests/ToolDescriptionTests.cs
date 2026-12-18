using ModelContextProtocol.Client;
using Snail.Imagery.Server.Application.Models;
using Snail.MCP.Imagery.Adapters.Cache;
using Snail.MCP.Imagery.Application.Embeddings;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Enlargements;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Tests;

/// <summary>The limits a tool's own description names, held to the code that keeps them: a number written in words drifts.</summary>
public sealed class ToolDescriptionTests
{
    [Fact]
    public async Task Edit_AsListed_NamesHowManyPhotosItTakes() =>
        Assert.Contains($"up to {DrawingLimits.MaxPhotos} photos", await DescriptionOfAsync("imagery_edit"), StringComparison.Ordinal);

    [Theory]
    [InlineData("imagery_enlarge")]
    [InlineData("imagery_enlarge_batch")]
    public async Task Enlarge_AsListed_NamesTheScalesOfTheLibrary(string tool) =>
        Assert.Contains($"{EnlargementLimits.MinScale} to {EnlargementLimits.MaxScale} times larger", await DescriptionOfAsync(tool), StringComparison.Ordinal);

    [Fact]
    public async Task Search_AsListed_NamesHowLongAVectorIsKept() =>
        Assert.Contains($"for {VectorCache.Kept.Days} days after the last search", await DescriptionOfAsync("imagery_search"), StringComparison.Ordinal);

    [Fact]
    public async Task Search_AsListed_NamesHowManyItAnswersWithWhenNotTold()
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        string most = (await client.ListToolsAsync()).Single(listed => listed.Name == "imagery_search").ProtocolTool.InputSchema
            .GetProperty("properties").GetProperty("most").GetProperty("description").GetString()!;

        Assert.Contains($"{SearchParameters.DefaultFound} when not given", most, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Models_AsListed_NamesWhenAModelCountsAsUnused() =>
        Assert.Contains($"nobody needed for {ModelRegistry.Recent.Days} days", await DescriptionOfAsync("imagery_models"), StringComparison.Ordinal);

    /// <summary>A purpose the server learns and the description does not name leaves the agent guessing what a model is for.</summary>
    [Fact]
    public async Task Models_AsListed_NamesEveryPurpose()
    {
        string description = await DescriptionOfAsync("imagery_models");
        string purposes = description[description.IndexOf("(purpose:", StringComparison.Ordinal)..description.IndexOf(')', StringComparison.Ordinal)];

        Assert.All(
            Enum.GetValues<ModelPurpose>().Where(purpose => purpose != ModelPurpose.Unknown),
            purpose => Assert.Contains(purpose.ToString().ToLowerInvariant(), purposes, StringComparison.Ordinal));
    }

    private static async Task<string> DescriptionOfAsync(string tool)
    {
        await using McpClient client = await ImageryServerProgram.UnconnectedAsync();

        return (await client.ListToolsAsync()).Single(listed => listed.Name == tool).Description.ReplaceLineEndings(" ");
    }
}
