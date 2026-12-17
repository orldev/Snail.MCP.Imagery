using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Domain.Models;

/// <summary>The models of the server.</summary>
/// <param name="Models">All of them, installed or not.</param>
/// <param name="Unlisted">Weights on its disk that are of none of them.</param>
public sealed record ModelList(IReadOnlyList<ImageryModel> Models, IReadOnlyList<UnlistedModel> Unlisted)
{
    /// <summary>What deleting the models nobody needed for a month would free.</summary>
    public long UnusedBytes => Models.Where(model => model.UnusedSince is not null).Sum(model => model.Bytes);
}
