namespace Snail.Imagery.Server.Configuration;

/// <summary>A program that runs weights of the same cache past the server.</summary>
internal sealed class NeighbourSettings
{
    /// <summary>Its name, as the models show it.</summary>
    public string Name { get; set; } = "";

    /// <summary>The models it runs, by the names of the catalog.</summary>
    public List<string> Models { get; set; } = [];
}
