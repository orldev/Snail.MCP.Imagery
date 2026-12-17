using Snail.MCP.Imagery.Domain.Batches;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery.History;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>What is done to each picture of a batch.</summary>
/// <param name="Kind">What the history calls it.</param>
/// <param name="Purpose">What a model that does it is for.</param>
/// <param name="Results">How many files it saves of each picture: a cutout with its mask saves two.</param>
/// <param name="IsSame">Whether work of the history was asked for with the same parameters.</param>
/// <param name="RunAsync">Does it to one picture.</param>
internal sealed record PictureStep(
    WorkKind Kind,
    ModelPurpose Purpose,
    int Results,
    Func<PastWork, bool> IsSame,
    Func<PlacedPicture, CancellationToken, Task<Answer<MadeItem<BatchedPicture>>>> RunAsync);
