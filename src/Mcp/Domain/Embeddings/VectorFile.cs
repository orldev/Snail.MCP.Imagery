namespace Snail.MCP.Imagery.Domain.Embeddings;

/// <summary>What the file of vectors holds.</summary>
/// <remarks>Only vectors of one model and revision compare, so both stand in the file.</remarks>
/// <param name="Model">The model that made the vectors.</param>
/// <param name="Revision">The revision of its weights.</param>
/// <param name="Dimensions">How many numbers each vector has.</param>
/// <param name="Pictures">The vectors of the pictures.</param>
/// <param name="Texts">The vectors of the texts.</param>
public sealed record VectorFile(
    string Model,
    string Revision,
    int Dimensions,
    IReadOnlyList<PictureVector> Pictures,
    IReadOnlyList<TextVector> Texts)
{
    /// <summary>The extension of a file of vectors.</summary>
    public const string Extension = ".json";
}
