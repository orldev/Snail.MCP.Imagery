namespace Snail.MCP.Imagery.Tests;

/// <summary>The classes that ask one Imagery server, which is started once for all of them.</summary>
[CollectionDefinition(Name)]
public sealed class ImageryCollection : ICollectionFixture<ImageryServerProgram>
{
    public const string Name = "Imagery server";
}
