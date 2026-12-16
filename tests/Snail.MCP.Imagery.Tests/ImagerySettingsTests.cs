using System.Collections;
using Snail.MCP.Imagery.Configuration;
using Snail.Sdk.Mcp.Hosting;

namespace Snail.MCP.Imagery.Tests;

/// <summary>Settings that cannot work are refused at start with the name of the variable; none at all is a start.</summary>
public sealed class ImagerySettingsTests
{
    [Fact]
    public void Read_WithNothingSet_HasNoServer() => Assert.False(Read("", "").HasServer);

    [Fact]
    public void Read_WithBoth_HasAServer() => Assert.True(Read("http://mini:11540", "k1").HasServer);

    [Theory]
    [InlineData("mini:11540", "k1", "SNAIL_MCP_IMAGERY_ADDRESS")]
    [InlineData("http://mini:11540", "", "SNAIL_MCP_IMAGERY_API_KEY")]
    [InlineData("", "k1", "SNAIL_MCP_IMAGERY_ADDRESS")]
    [InlineData("http://mini:11540", "k-1", "SNAIL_MCP_IMAGERY_API_KEY")]
    public void Read_WithWhatCannotWork_RefusesToStart(string address, string key, string variable)
    {
        StartRefusedException refused = Assert.Throws<StartRefusedException>(() => Read(address, key));

        Assert.Contains(variable, refused.Message, StringComparison.Ordinal);
    }

    private static ImagerySettings Read(string address, string key) =>
        ImagerySettings.Read(null, new Hashtable { ["SNAIL_MCP_IMAGERY_ADDRESS"] = address, ["SNAIL_MCP_IMAGERY_API_KEY"] = key });
}
