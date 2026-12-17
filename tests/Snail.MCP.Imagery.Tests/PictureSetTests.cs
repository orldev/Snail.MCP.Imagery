using Snail.MCP.Imagery.Adapters.Files;
using Snail.Sdk.Mcp.Testing;

namespace Snail.MCP.Imagery.Tests;

/// <summary>The pictures a call names by their folders.</summary>
public sealed class PictureSetTests : IDisposable
{
    private readonly string _root = TestFolder.Create();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <summary>A picture to search like is named as the user spelled it: where the disk takes both spellings for one file, it is still left out.</summary>
    [Fact]
    public void Of_AFolderWithThePatternSpelledOtherwise_LeavesItOutWhereTheDiskTakesItForOne()
    {
        File.WriteAllBytes(Path.Combine(_root, "lemon.png"), [1]);
        File.WriteAllBytes(Path.Combine(_root, "pear.png"), [2]);
        string pattern = Path.Combine(_root, "LEMON.png");
        IReadOnlyList<string> expected = File.Exists(pattern) ? ["pear.png"] : ["lemon.png", "pear.png"];

        IReadOnlyList<string> found = PictureSet.Of([_root], pattern, CancellationToken.None).Value!;

        Assert.Equal(expected, found.Select(Path.GetFileName));
    }
}
