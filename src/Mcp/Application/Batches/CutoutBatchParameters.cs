namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>Pictures whose subjects somebody wants cut out.</summary>
/// <param name="Pictures">The pictures, or the folders they lie in.</param>
/// <param name="Folder">Where the subjects go.</param>
public sealed record CutoutBatchParameters(IReadOnlyList<string> Pictures, string Folder) : BatchParameters(Pictures, Folder)
{
    /// <summary>Whether a mask goes beside each subject.</summary>
    public bool IsMasked { get; init; }
}
