namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>Pictures somebody looks for.</summary>
/// <param name="Pictures">The files and folders to look among.</param>
public sealed record SearchParameters(IReadOnlyList<string> Pictures)
{
    /// <summary>The most pictures a search answers with.</summary>
    public const int MaxFound = 100;

    /// <summary>What they show; left out when the search goes by a picture.</summary>
    public string? Words { get; init; }

    /// <summary>The picture they are alike to; left out when the search goes by words.</summary>
    public string? Like { get; init; }

    /// <summary>How many to answer with.</summary>
    public int Most { get; init; } = 10;

    /// <summary>The model; the server's usual one when it is left out.</summary>
    public string? Model { get; init; }
}
