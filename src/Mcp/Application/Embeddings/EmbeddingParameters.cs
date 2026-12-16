namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>Vectors somebody wants in a file.</summary>
/// <param name="File">Where they go.</param>
public sealed record EmbeddingParameters(string File)
{
    /// <summary>The files and folders of the pictures.</summary>
    public IReadOnlyList<string> Pictures { get; init; } = [];

    /// <summary>The texts.</summary>
    public IReadOnlyList<string> Texts { get; init; } = [];

    /// <summary>The model; the server's usual one when it is left out.</summary>
    public string? Model { get; init; }
}
